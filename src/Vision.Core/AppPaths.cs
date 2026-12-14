using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Vision.Desktop;

public static class AppPaths
{
    // In a macOS bundle the program is in Contents/MacOS and its data in Contents/Resources.
    private static string Assets { get; } = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Assets"),
        Path.Combine(AppContext.BaseDirectory, "Assets"),
    }.FirstOrDefault(Directory.Exists) ?? Path.Combine(AppContext.BaseDirectory, "Assets");

    public static string MattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32.onnx");

    /// <summary>Fixed-size variant for CoreML, see tools/make_coreml_model.py. Shipped only with the macOS app.</summary>
    public static string CoreMlMattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32_coreml.onnx");

    public static string BuiltInBackgrounds => Path.Combine(Assets, "Backgrounds");

    public static string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vision");

    public static string UserBackgrounds => Path.Combine(UserData, "Backgrounds");

    public static string SettingsFile => Path.Combine(UserData, "settings.json");
}