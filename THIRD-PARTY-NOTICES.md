# Komponenty zewnętrzne

Vision korzysta z poniższych bibliotek i modeli. Każdy z nich podlega własnej licencji; pełne treści licencji znajdują się w repozytoriach źródłowych podanych niżej.

## Dołączane do aplikacji Windows

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Softcam | kamera wirtualna (filtr DirectShow) | MIT | https://github.com/tshino/softcam |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| ONNX Runtime (DirectML) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Dołączane do aplikacji macOS

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Avalonia | interfejs aplikacji | MIT | https://github.com/AvaloniaUI/Avalonia |
| SkiaSharp, HarfBuzzSharp | rysowanie interfejsu (zależności Avalonia) | MIT | https://github.com/mono/SkiaSharp |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx` oraz jego wersja o stałym rozmiarze `rvm_mobilenetv3_fp32_coreml.onnx`, utworzona skryptem `tools/make_coreml_model.py`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| ONNX Runtime (CoreML) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Dołączane do aplikacji Android

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| .NET MAUI | interfejs aplikacji | MIT | https://github.com/dotnet/maui |
| AndroidX CameraX (powiązania .NET) | obsługa aparatu | Apache-2.0 / MIT | https://github.com/dotnet/android-libraries |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Uwagi

- Softcam zawiera bibliotekę DirectShow Base Classes z Microsoft Windows Samples (licencja MIT).
- Model Robust Video Matting jest udostępniany na licencji GPL-3.0; z tego powodu cały projekt Vision jest udostępniany na tej samej licencji.
