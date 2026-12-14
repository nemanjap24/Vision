// Thin C API over AVFoundation (camera capture), CoreMediaIO (OBS virtual camera) and
// ServiceManagement (open at login). Built with the Command Line Tools; full Xcode is not needed.

#import <AVFoundation/AVFoundation.h>
#import <Accelerate/Accelerate.h>
#import <CoreMediaIO/CMIOHardware.h>
#import <Foundation/Foundation.h>
#import <ServiceManagement/ServiceManagement.h>

#define VM_EXPORT __attribute__((visibility("default")))

enum {
    VM_OK = 0,
    VM_NOT_FOUND = 1,
    VM_ACCESS_DENIED = 2,
    VM_FAILED = 3,
    VM_DISCONNECTED = 4,
};

typedef void (*vm_camera_found)(void *context, const char *uid, const char *name);
typedef void (*vm_frame)(void *context, const uint8_t *bgra, int width, int height, int stride);
typedef void (*vm_stopped)(void *context, int code, const char *message);

static NSString *const kOBSCameraUID = @"7626645E-4425-469E-9D8B-97E0FA59AC75";

#pragma mark - Cameras

static BOOL IsOBSCamera(AVCaptureDevice *device) {
    return [device.uniqueID caseInsensitiveCompare:kOBSCameraUID] == NSOrderedSame;
}

VM_EXPORT void vm_list_cameras(vm_camera_found found, void *context) {
    @autoreleasepool {
        NSMutableArray<AVCaptureDeviceType> *types = [@[ AVCaptureDeviceTypeBuiltInWideAngleCamera ] mutableCopy];
        if (@available(macOS 14.0, *)) {
            [types addObject:AVCaptureDeviceTypeExternal];
            [types addObject:AVCaptureDeviceTypeContinuityCamera];
        } else {
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
            [types addObject:AVCaptureDeviceTypeExternalUnknown];
#pragma clang diagnostic pop
        }
        AVCaptureDeviceDiscoverySession *session =
            [AVCaptureDeviceDiscoverySession discoverySessionWithDeviceTypes:types
                                                                   mediaType:AVMediaTypeVideo
                                                                    position:AVCaptureDevicePositionUnspecified];
        for (AVCaptureDevice *device in session.devices) {
            // Our own output must not be offered as an input.
            if (!IsOBSCamera(device))
                found(context, device.uniqueID.UTF8String, device.localizedName.UTF8String);
        }
    }
}

// Blocks until the user answers the system prompt; call off the main thread.
VM_EXPORT int vm_request_camera_access(void) {
    switch ([AVCaptureDevice authorizationStatusForMediaType:AVMediaTypeVideo]) {
        case AVAuthorizationStatusAuthorized:
            return VM_OK;
        case AVAuthorizationStatusNotDetermined: {
            __block BOOL allowed = NO;
            dispatch_semaphore_t answered = dispatch_semaphore_create(0);
            [AVCaptureDevice requestAccessForMediaType:AVMediaTypeVideo
                                     completionHandler:^(BOOL granted) {
                                         allowed = granted;
                                         dispatch_semaphore_signal(answered);
                                     }];
            dispatch_semaphore_wait(answered, DISPATCH_TIME_FOREVER);
            return allowed ? VM_OK : VM_ACCESS_DENIED;
        }
        default:
            return VM_ACCESS_DENIED;
    }
}

@interface VMCamera : NSObject <AVCaptureVideoDataOutputSampleBufferDelegate>
@end

@implementation VMCamera {
    AVCaptureSession *_session;
    AVCaptureDevice *_device;
    dispatch_queue_t _queue;
    vm_frame _onFrame;
    vm_stopped _onStopped;
    void *_context;
    BOOL _stopped; // Only touched on _queue.
}

- (int)startWithUID:(NSString *)uid frame:(vm_frame)onFrame stopped:(vm_stopped)onStopped context:(void *)context {
    _device = [AVCaptureDevice deviceWithUniqueID:uid];
    if (!_device)
        return VM_NOT_FOUND;

    _onFrame = onFrame;
    _onStopped = onStopped;
    _context = context;
    _queue = dispatch_queue_create("vision.camera", DISPATCH_QUEUE_SERIAL);
    _session = [AVCaptureSession new];

    AVCaptureDeviceInput *input = [AVCaptureDeviceInput deviceInputWithDevice:_device error:nil];
    AVCaptureVideoDataOutput *output = [AVCaptureVideoDataOutput new];
    output.videoSettings = @{(id)kCVPixelBufferPixelFormatTypeKey : @(kCVPixelFormatType_32BGRA)};
    output.alwaysDiscardsLateVideoFrames = YES;
    [output setSampleBufferDelegate:self queue:_queue];

    if (!input || ![_session canAddInput:input] || ![_session canAddOutput:output])
        return VM_FAILED;

    [_session beginConfiguration];
    [_session addInput:input];
    [_session addOutput:output];
    if ([_session canSetSessionPreset:AVCaptureSessionPreset1280x720])
        _session.sessionPreset = AVCaptureSessionPreset1280x720;
    [_session commitConfiguration];

    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    [center addObserver:self selector:@selector(deviceGone:)
                   name:AVCaptureDeviceWasDisconnectedNotification object:_device];
    [center addObserver:self selector:@selector(sessionFailed:)
                   name:AVCaptureSessionRuntimeErrorNotification object:_session];

    [_session startRunning];
    if (!_session.running) {
        [self stop];
        return VM_FAILED;
    }
    return VM_OK;
}

- (void)captureOutput:(AVCaptureOutput *)output
    didOutputSampleBuffer:(CMSampleBufferRef)sample
           fromConnection:(AVCaptureConnection *)connection {
    CVImageBufferRef image = CMSampleBufferGetImageBuffer(sample);
    if (_stopped || !image)
        return;
    CVPixelBufferLockBaseAddress(image, kCVPixelBufferLock_ReadOnly);
    _onFrame(_context, CVPixelBufferGetBaseAddress(image), (int)CVPixelBufferGetWidth(image),
             (int)CVPixelBufferGetHeight(image), (int)CVPixelBufferGetBytesPerRow(image));
    CVPixelBufferUnlockBaseAddress(image, kCVPixelBufferLock_ReadOnly);
}

- (void)deviceGone:(NSNotification *)note {
    [self reportStopped:VM_DISCONNECTED message:""];
}

- (void)sessionFailed:(NSNotification *)note {
    NSError *error = note.userInfo[AVCaptureSessionErrorKey];
    [self reportStopped:VM_FAILED message:error.localizedDescription.UTF8String ?: ""];
}

- (void)reportStopped:(int)code message:(const char *)message {
    NSString *text = @(message);
    dispatch_async(_queue, ^{
        if (!self->_stopped)
            self->_onStopped(self->_context, code, text.UTF8String);
    });
}

// After this returns no callback is running or will run.
- (void)stop {
    [NSNotificationCenter.defaultCenter removeObserver:self];
    dispatch_sync(_queue, ^{ self->_stopped = YES; });
    [_session stopRunning];
}
@end

VM_EXPORT void *vm_camera_start(const char *uid, vm_frame onFrame, vm_stopped onStopped, void *context, int *result) {
    @autoreleasepool {
        VMCamera *camera = [VMCamera new];
        *result = [camera startWithUID:@(uid) frame:onFrame stopped:onStopped context:context];
        return *result == VM_OK ? (void *)CFBridgingRetain(camera) : NULL;
    }
}

VM_EXPORT void vm_camera_stop(void *handle) {
    @autoreleasepool {
        VMCamera *camera = CFBridgingRelease(handle);
        [camera stop];
    }
}

#pragma mark - OBS virtual camera

static NSData *CopyProperty(CMIOObjectID object, CMIOObjectPropertySelector selector) {
    CMIOObjectPropertyAddress address = {selector, kCMIOObjectPropertyScopeGlobal, kCMIOObjectPropertyElementMain};
    UInt32 size = 0, used = 0;
    if (CMIOObjectGetPropertyDataSize(object, &address, 0, NULL, &size) != noErr || size == 0)
        return nil;
    NSMutableData *data = [NSMutableData dataWithLength:size];
    if (CMIOObjectGetPropertyData(object, &address, 0, NULL, size, &used, data.mutableBytes) != noErr)
        return nil;
    data.length = used;
    return data;
}

static CMIOObjectID FindOBSDevice(void) {
    NSData *devices = CopyProperty(kCMIOObjectSystemObject, kCMIOHardwarePropertyDevices);
    const CMIOObjectID *ids = devices.bytes;
    for (NSUInteger i = 0; i < devices.length / sizeof(CMIOObjectID); i++) {
        NSData *value = CopyProperty(ids[i], kCMIODevicePropertyDeviceUID);
        if (value.length != sizeof(CFStringRef))
            continue;
        NSString *uid = CFBridgingRelease(*(const CFStringRef *)value.bytes);
        if ([uid caseInsensitiveCompare:kOBSCameraUID] == NSOrderedSame)
            return ids[i];
    }
    return kCMIOObjectUnknown;
}

static void QueueAltered(CMIOStreamID stream, void *token, void *context) {}

@interface VMVirtualCamera : NSObject
@end

@implementation VMVirtualCamera {
    CMIOObjectID _device;
    CMIOStreamID _sink;
    CMSimpleQueueRef _bufferQueue;
    CMVideoFormatDescriptionRef _format;
    CVPixelBufferPoolRef _pool;
    CVPixelBufferRef _latest; // Guarded by @synchronized(self).
    dispatch_source_t _timer;
    dispatch_queue_t _queue;
    NSMutableData *_bgra;
    int _width, _height;
    BOOL _started;
}

- (int)openWidth:(int)width height:(int)height fps:(float)fps {
    _width = width;
    _height = height;
    _bgra = [NSMutableData dataWithLength:(NSUInteger)width * height * 4];

    _device = FindOBSDevice();
    if (_device == kCMIOObjectUnknown)
        return VM_NOT_FOUND;

    // The extension publishes its source stream first and the sink second.
    NSData *streams = CopyProperty(_device, kCMIODevicePropertyStreams);
    if (streams.length < 2 * sizeof(CMIOStreamID))
        return VM_FAILED;
    _sink = ((const CMIOStreamID *)streams.bytes)[1];

    // Frames are forwarded unchanged, so they must match the format the camera announces to apps.
    CMVideoDimensions size = {1920, 1080};
    NSData *value = CopyProperty(_sink, kCMIOStreamPropertyFormatDescription);
    if (value.length == sizeof(CMFormatDescriptionRef)) {
        CMFormatDescriptionRef announced = *(const CMFormatDescriptionRef *)value.bytes;
        if (announced) {
            size = CMVideoFormatDescriptionGetDimensions(announced);
            CFRelease(announced);
        }
    }

    NSDictionary *attributes = @{
        (id)kCVPixelBufferPixelFormatTypeKey : @(kCVPixelFormatType_32BGRA),
        (id)kCVPixelBufferWidthKey : @(size.width),
        (id)kCVPixelBufferHeightKey : @(size.height),
        (id)kCVPixelBufferIOSurfacePropertiesKey : @{},
    };
    if (CVPixelBufferPoolCreate(NULL, NULL, (__bridge CFDictionaryRef)attributes, &_pool) != kCVReturnSuccess ||
        CMVideoFormatDescriptionCreate(NULL, kCVPixelFormatType_32BGRA, size.width, size.height, NULL, &_format) != noErr)
        return VM_FAILED;

    if (CMIOStreamCopyBufferQueue(_sink, QueueAltered, NULL, &_bufferQueue) != noErr || !_bufferQueue)
        return VM_FAILED;
    if (CMIODeviceStartStream(_device, _sink) != noErr)
        return VM_FAILED;
    _started = YES;

    // The camera only forwards what it receives. Repeating the last frame keeps the picture alive for
    // apps that connect while the source is idle.
    _queue = dispatch_queue_create("vision.virtualcam", DISPATCH_QUEUE_SERIAL);
    _timer = dispatch_source_create(DISPATCH_SOURCE_TYPE_TIMER, 0, 0, _queue);
    dispatch_source_set_timer(_timer, DISPATCH_TIME_NOW, (uint64_t)(NSEC_PER_SEC / fps), NSEC_PER_MSEC);
    __weak VMVirtualCamera *weakSelf = self;
    dispatch_source_set_event_handler(_timer, ^{ [weakSelf enqueueLatest]; });
    dispatch_resume(_timer);
    return VM_OK;
}

- (int)send:(const uint8_t *)bgr {
    vImage_Buffer source = {(void *)bgr, (vImagePixelCount)_height, (vImagePixelCount)_width, (size_t)_width * 3};
    vImage_Buffer full = {_bgra.mutableBytes, (vImagePixelCount)_height, (vImagePixelCount)_width, (size_t)_width * 4};
    // Only the position of the alpha byte matters here, so the RGB variant also fits BGR.
    if (vImageConvert_RGB888toRGBA8888(&source, NULL, 255, &full, false, kvImageNoFlags) != kvImageNoError)
        return VM_FAILED;

    CVPixelBufferRef buffer = NULL;
    if (CVPixelBufferPoolCreatePixelBuffer(NULL, _pool, &buffer) != kCVReturnSuccess)
        return VM_FAILED;
    CVPixelBufferLockBaseAddress(buffer, 0);
    vImage_Buffer target = {CVPixelBufferGetBaseAddress(buffer), CVPixelBufferGetHeight(buffer),
                            CVPixelBufferGetWidth(buffer), CVPixelBufferGetBytesPerRow(buffer)};
    vImage_Error error = vImageScale_ARGB8888(&full, &target, NULL, kvImageNoFlags);
    CVPixelBufferUnlockBaseAddress(buffer, 0);
    if (error != kvImageNoError) {
        CVPixelBufferRelease(buffer);
        return VM_FAILED;
    }

    @synchronized(self) {
        CVPixelBufferRelease(_latest);
        _latest = buffer;
    }
    return VM_OK;
}

- (void)enqueueLatest {
    if (CMSimpleQueueGetCount(_bufferQueue) >= CMSimpleQueueGetCapacity(_bufferQueue))
        return;

    CVPixelBufferRef buffer;
    @synchronized(self) {
        buffer = CVPixelBufferRetain(_latest);
    }
    if (!buffer)
        return;

    CMSampleTimingInfo timing = {kCMTimeInvalid, CMClockGetTime(CMClockGetHostTimeClock()), kCMTimeInvalid};
    CMSampleBufferRef sample = NULL;
    // The consumer releases the sample it dequeues.
    if (CMSampleBufferCreateForImageBuffer(NULL, buffer, true, NULL, NULL, _format, &timing, &sample) == noErr &&
        CMSimpleQueueEnqueue(_bufferQueue, sample) != noErr)
        CFRelease(sample);
    CVPixelBufferRelease(buffer);
}

- (void)close {
    if (_timer) {
        dispatch_source_cancel(_timer);
        dispatch_sync(_queue, ^{});
        _timer = nil;
    }
    if (_started)
        CMIODeviceStopStream(_device, _sink);
    _started = NO;
}

- (void)dealloc {
    [self close];
    CVPixelBufferRelease(_latest);
    CVPixelBufferPoolRelease(_pool);
    if (_bufferQueue) CFRelease(_bufferQueue);
    if (_format) CFRelease(_format);
}
@end

VM_EXPORT void *vm_vcam_open(int width, int height, float fps, int *result) {
    @autoreleasepool {
        VMVirtualCamera *camera = [VMVirtualCamera new];
        *result = [camera openWidth:width height:height fps:fps];
        return *result == VM_OK ? (void *)CFBridgingRetain(camera) : NULL;
    }
}

VM_EXPORT int vm_vcam_send(void *handle, const uint8_t *bgr) {
    @autoreleasepool {
        return [(__bridge VMVirtualCamera *)handle send:bgr];
    }
}

VM_EXPORT void vm_vcam_close(void *handle) {
    @autoreleasepool {
        VMVirtualCamera *camera = CFBridgingRelease(handle);
        [camera close];
    }
}

#pragma mark - Open at login

VM_EXPORT int vm_login_item_enabled(void) {
    return SMAppService.mainAppService.status == SMAppServiceStatusEnabled;
}

// Returns NULL on success or an error message to release with free().
VM_EXPORT char *vm_login_item_set(int enabled) {
    @autoreleasepool {
        NSError *error = nil;
        SMAppService *service = SMAppService.mainAppService;
        BOOL ok = enabled ? [service registerAndReturnError:&error] : [service unregisterAndReturnError:&error];
        return ok ? NULL : strdup(error.localizedDescription.UTF8String ?: "unknown error");
    }
}
