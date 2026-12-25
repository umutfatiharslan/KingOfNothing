using System;
using System.IO;
using KingOfNothing.Testing;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// Starts the in-game tests from the menu "King of Nothing/Tests" or from a file: TestRuns/command.txt next to the
    /// Assets folder with one of: refresh | play | stop | run Name Name... (the file is deleted when it is read).
    /// Nothing happens while the TestRuns folder does not exist.
    /// </summary>
    [InitializeOnLoad]
    public static class TestRemote
    {
        static double next;
        static string FilePath => Path.Combine(GameTests.Dir, "command.txt");

        static TestRemote() => EditorApplication.update += Tick;

        [MenuItem("King of Nothing/Tests/Run All Scenarios (Play mode, throw-away world)")]
        static void RunAll()
        {
            if (EditorApplication.isPlaying) GameTests.Run("*");
            else Debug.LogWarning("[Tests] Press Play first (a throw-away world).");
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.5;
            if (!Directory.Exists(GameTests.Dir)) return;
            string state = $"{DateTime.Now:HH:mm:ss} {(EditorApplication.isCompiling ? "compiling" : EditorApplication.isPlaying ? "playing" : "stopped")}{(EditorApplication.isPlaying && GameTests.Running ? " running" : "")}";
            try
            {
                File.WriteAllText(Path.Combine(GameTests.Dir, "state.txt"), state + (EditorUtility.scriptCompilationFailed ? " COMPILE ERRORS" : ""));
                if (EditorApplication.isCompiling || !File.Exists(FilePath) || (EditorApplication.isPlaying && GameTests.Running && !File.ReadAllText(FilePath).StartsWith("stop"))) return;
                string command = File.ReadAllText(FilePath).Trim();
                File.Delete(FilePath);
                if (command == "refresh") AssetDatabase.Refresh();
                else if (command == "play") EditorApplication.isPlaying = true;
                else if (command == "stop") EditorApplication.isPlaying = false;
                else if (command == "restart") EditorApplication.OpenProject(Directory.GetParent(Application.dataPath).FullName);
                else if (command.StartsWith("menu ")) Debug.Log($"[Tests] {command.Substring(5)}: {EditorApplication.ExecuteMenuItem(command.Substring(5))}");
                else if (command.StartsWith("run ") && EditorApplication.isPlaying) GameTests.Run(command.Substring(4));
            }
            catch (IOException) { }
        }
    }
}
