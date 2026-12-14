using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Desktop.Video;

public static class OutputFormat
{
    public const int Width = 1280;
    public const int Height = 720;
    public const int Stride = Width * 3;
    public const int BufferSize = Stride * Height;
    public const float FrameRate = 30;
}