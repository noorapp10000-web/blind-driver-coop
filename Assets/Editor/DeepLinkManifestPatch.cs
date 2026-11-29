#if UNITY_EDITOR
using System.IO;
using UnityEditor.Android;

// Adds the blinddriver://join/<code> intent filter to the generated Android manifest
// (a hand-written Assets/Plugins manifest breaks Unity 6, so we patch the generated one).
public class DeepLinkManifestPatch : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 100; } }

    const string Filter =
        "\n            <intent-filter>\n" +
        "                <action android:name=\"android.intent.action.VIEW\" />\n" +
        "                <category android:name=\"android.intent.category.DEFAULT\" />\n" +
        "                <category android:name=\"android.intent.category.BROWSABLE\" />\n" +
        "                <data android:scheme=\"blinddriver\" android:host=\"join\" />\n" +
        "            </intent-filter>";

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string[] candidates =
        {
            Path.Combine(path, "src/main/AndroidManifest.xml"),
            Path.Combine(path, "../launcher/src/main/AndroidManifest.xml"),
        };
        foreach (var f in candidates)
        {
            if (!File.Exists(f)) continue;
            var s = File.ReadAllText(f);
            if (s.Contains("android:scheme=\"blinddriver\"")) continue;
            int launcher = s.IndexOf("android.intent.category.LAUNCHER");
            if (launcher < 0) continue;
            int end = s.IndexOf("</intent-filter>", launcher);
            if (end < 0) continue;
            end += "</intent-filter>".Length;
            s = s.Insert(end, Filter);
            File.WriteAllText(f, s);
            UnityEngine.Debug.Log("[BD] deep link filter added to " + f);
        }
    }
}
#endif
