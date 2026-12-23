#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace PopulousRemake.Editor
{
    public static class ShamanTrialBuild
    {
        // Dedicated name = separate Windows preferences, logs and window title.
        // Use a new folder so a comparison can never overlay a live game.
        public static void Windows()
        {
            string[] args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args,"-shamanOutput");
            if (arg<0 || arg+1>=args.Length)
                throw new ArgumentException("Pass -shamanOutput followed by a new output directory.");
            string path=Path.GetFullPath(args[arg+1]);
            if (Directory.Exists(path) || File.Exists(path))
                throw new IOException("Choose an unused output directory.");
            string name=PlayerSettings.productName;
            int width=PlayerSettings.defaultScreenWidth, height=PlayerSettings.defaultScreenHeight;
            try
            {
                PlayerSettings.productName="Shaman Trial";
                PlayerSettings.defaultScreenWidth=1600;
                PlayerSettings.defaultScreenHeight=900;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                    locationPathName=Path.Combine(path,"Shaman Trial.exe"),
                    target=BuildTarget.StandaloneWindows64,
                    extraScriptingDefines=new[]{"SHAMAN_TRIAL_ONLY"},
                    options=BuildOptions.None
                });
                if (report.summary.result!=BuildResult.Succeeded)
                    throw new InvalidOperationException("Shaman trial build failed.");
            }
            finally
            {
                PlayerSettings.productName=name;
                PlayerSettings.defaultScreenWidth=width;
                PlayerSettings.defaultScreenHeight=height;
            }
        }
    }
}
#endif
