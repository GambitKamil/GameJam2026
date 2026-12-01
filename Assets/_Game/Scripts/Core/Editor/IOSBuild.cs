using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// iPhone build: player settings for a landscape phone game, and two builds that export an Xcode project.
//   Simulator -> Builds/iOS-Simulator (runs in the iPhone simulator on this Mac, no Apple account needed)
//   Device    -> Builds/iOS           (open Unity-iPhone.xcodeproj in Xcode, pick your Team, Run on the iPhone)
// The bundle id is a placeholder until the App Store Connect record exists; change it in one place here.
public static class IOSBuild
{
    public const string BundleId = "com.gamejam2026.prisonescape";
    private const string SimulatorPath = "Builds/iOS-Simulator";
    private const string DevicePath = "Builds/iOS";

    [MenuItem("Game Jam/iOS/Apply iPhone settings")]
    public static void ApplySettingsFromMenu() => Debug.Log(ApplySettings());

    public static string ApplySettings()
    {
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, BundleId);
        if (string.IsNullOrEmpty(PlayerSettings.iOS.buildNumber) || PlayerSettings.iOS.buildNumber == "0")
            PlayerSettings.iOS.buildNumber = "1";

        // Side-view game: landscape only, either way round.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.statusBarHidden = true;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.iOS.hideHomeButton = true;
        // Thumbs live at the screen edges: the first swipe there goes to the game, not to iOS.
        PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;

        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1);   // ARM64
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.appInBackgroundBehavior = iOSAppInBackgroundBehavior.Suspend;
        AssetDatabase.SaveAssets();
        return $"iPhone settings applied: {BundleId}, landscape, iOS 15+, IL2CPP ARM64.";
    }

    [MenuItem("Game Jam/iOS/Build for iPhone simulator")]
    public static void BuildSimulatorFromMenu() => Debug.Log(BuildSimulator());

    [MenuItem("Game Jam/iOS/Build Xcode project for iPhone")]
    public static void BuildDeviceFromMenu() => Debug.Log(BuildDevice());

    public static string BuildSimulator()
    {
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        try { return Build(SimulatorPath); }
        finally { PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK; AssetDatabase.SaveAssets(); }
    }

    public static string BuildDevice()
    {
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        return Build(DevicePath);
    }

    private static string Build(string path)
    {
        ApplySettings();
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = path,
            target = BuildTarget.iOS,
            targetGroup = BuildTargetGroup.iOS,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        string result = $"iOS build {summary.result} -> {Path.GetFullPath(path)} " +
            $"({summary.totalErrors} errors, {summary.totalTime.TotalMinutes:F1} min)";
        File.WriteAllText(Path.Combine("Logs", "ios-build-result.txt"), result);
        return result;
    }

#if UNITY_IOS
    // The game uses no encryption of its own: answer App Store Connect's export-compliance question
    // in Info.plist so every TestFlight upload does not stop to ask.
    [UnityEditor.Callbacks.PostProcessBuild(100)]
    private static void MarkNoEncryption(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new UnityEditor.iOS.Xcode.PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        plist.WriteToFile(plistPath);
    }
#endif
}
