using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        public static void BuildMac() => BuildDesktopPlayer(BuildTarget.StandaloneOSX);
        public static void BuildLanProbe() => BuildDesktopPlayer(BuildTarget.StandaloneOSX, true);
        [MenuItem("Shampoo Fairy/Build/Windows LAN Probe")]
        public static void BuildWindowsProbe() => BuildDesktopPlayer(BuildTarget.StandaloneWindows64, true);
        [MenuItem("Shampoo Fairy/Build/Windows v31 (2D + 3D)")]
        public static void BuildWindows() => BuildDesktopPlayer(BuildTarget.StandaloneWindows64);
        public static void BuildWindowsBundle() { BuildWindows(); BuildWindowsProbe(); }

        static void BuildDesktopPlayer(BuildTarget platform, bool probe = false)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before building.");
            bool windows = platform == BuildTarget.StandaloneWindows64;
            if (windows && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, platform))
                throw new InvalidOperationException("Install Windows Build Support (Mono) for this Unity Editor.");
            var target=UnityEditor.Build.NamedBuildTarget.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(target);
            var id=PlayerSettings.GetApplicationIdentifier(target);
            var mode=PlayerSettings.fullScreenMode;
            var size=new Vector2Int(PlayerSettings.defaultScreenWidth,PlayerSettings.defaultScreenHeight);
            var resize=PlayerSettings.resizableWindow;
            var title=PlayerSettings.productName;
            try
            {
                PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth=1280;
                PlayerSettings.defaultScreenHeight=800;
                PlayerSettings.resizableWindow=true;
                var name = probe ? "Bubble Manor Probe" : "Bubble Manor v31";
                // Keep the release filename separate from the game's display title.
                if (probe) PlayerSettings.productName = name;
                PlayerSettings.SetApplicationIdentifier(target, probe ? "com.shampoofairy.manor.probe" : "com.shampoofairy.manor.v31");
                if (windows && backend != ScriptingImplementation.Mono2x)
                    PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                var output = windows ? $"Builds/{name} Windows x64/{name}.exe" : $"Builds/{name}.app";
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { MvpBuilder.Path }, locationPathName = output,
                    target = platform, subtarget = (int)StandaloneBuildSubtarget.Player, options = BuildOptions.None,
                    extraScriptingDefines = probe ? new[] { "MANOR_LAN_PROBE" } : Array.Empty<string>()
                });
                if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception(report.summary.result.ToString());
                if (windows) return;
                var plist = output + "/Contents/Info.plist";
                var xml = new System.Xml.XmlDocument { XmlResolver = null };
                xml.Load(plist);
                // Mono adds an empty DTD subset ([]) on save. macOS rejects it and
                // cannot bind the bundle identifier or permission text when signing.
                if (xml.DocumentType != null) xml.RemoveChild(xml.DocumentType);
                var dict = xml.SelectSingleNode("/plist/dict");
                // Keep the Korean bundle title. macOS codesign can crash resolving
                // a Hangul executable path when signing the updated Info.plist.
                var executable = dict.SelectSingleNode("key[.='CFBundleExecutable']/following-sibling::string[1]");
                if (executable.InnerText != name)
                {
                    var binaries = Path.Combine(output, "Contents", "MacOS");
                    var source = Path.Combine(binaries, executable.InnerText);
                    var destination = Path.Combine(binaries, name);
                    if (File.Exists(destination)) File.Replace(source, destination, null);
                    else File.Move(source, destination);
                    executable.InnerText = name;
                }
                var usage = dict.SelectSingleNode("key[.='NSLocalNetworkUsageDescription']/following-sibling::string[1]");
                if (usage == null)
                {
                    dict.AppendChild(xml.CreateElement("key")).InnerText = "NSLocalNetworkUsageDescription";
                    usage = dict.AppendChild(xml.CreateElement("string"));
                }
                usage.InnerText = "같은 네트워크의 버블 저택 방을 찾고 다른 플레이어와 함께 경기합니다.";
                using (var writer = System.Xml.XmlWriter.Create(plist, new System.Xml.XmlWriterSettings {
                    Encoding = new System.Text.UTF8Encoding(false), Indent = true }))
                    xml.Save(writer);
            }
            finally
            {
                if (windows && backend != ScriptingImplementation.Mono2x)
                    PlayerSettings.SetScriptingBackend(target, backend);
                PlayerSettings.fullScreenMode=mode;
                PlayerSettings.defaultScreenWidth=size.x;
                PlayerSettings.defaultScreenHeight=size.y;
                PlayerSettings.resizableWindow=resize;
                PlayerSettings.productName=title;
                PlayerSettings.SetApplicationIdentifier(target,id);
            }
        }

        public static void Capture(Camera cam,string name, Action<Texture2D> inspect = null)
        {
            var rt=RenderTexture.GetTemporary(1536,960,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            float aspect=cam.aspect;
            try
            {
                cam.aspect=1.6f;
                var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
                RenderPipeline.SubmitRenderRequest(cam,request);
                RenderPipeline.SubmitRenderRequest(cam,request);
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                tex.Apply();
                inspect?.Invoke(tex);
                File.WriteAllBytes("Logs/"+name+".png",tex.EncodeToPNG());
            }
            finally
            {
                cam.aspect=aspect;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
