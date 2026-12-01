using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Wayfarer.Battle
{
    /// The battle's rules asked of Python while the game is being built: starts the Python
    /// project's tools/serve.py as a child process and talks to it a JSON line at a time (see that
    /// file for the protocol). Answers are read on a thread and handed back on the main thread by
    /// Pump(), so a slow planner never freezes the screen. Dispose() ends the process.
    public sealed class PythonEngine : IDisposable
    {
        [Serializable]
        class Request
        {
            public int id;
            public string cmd, scenario = "", path = "";
            public int seed;
            public ActionJson action;
            public string[] dirs, heroes, enemies;
            public string biome = "";
        }

        [Serializable] class Head { public int id; public bool ok; public string error; }

        readonly Process process;
        readonly StreamWriter input;
        readonly ConcurrentQueue<string> answers = new(), logs = new();
        readonly Dictionary<int, Action<string>> waiting = new();
        int nextId;

        public bool Busy => waiting.Count > 0;
        public bool Alive => process != null && !process.HasExited;

        /// `python`: the interpreter (absolute, or relative to `project`); `project`: the Python
        /// repository (absolute, or relative to the Unity project folder).
        public PythonEngine(string python, string project)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            project = Path.GetFullPath(Path.Combine(root, project));
            python = Path.GetFullPath(Path.Combine(project, python));
            if (!File.Exists(python)) throw new FileNotFoundException($"Python not found: {python}");
            if (!File.Exists(Path.Combine(project, "tools", "serve.py"))) throw new FileNotFoundException($"no tools/serve.py in {project}");
            var info = new ProcessStartInfo(python, "tools/serve.py")
            {
                WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            info.EnvironmentVariables["PYTHONUTF8"] = "1";
            info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            process = Process.Start(info);
            input = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            Read(process.StandardOutput, answers);
            Read(process.StandardError, logs);
        }

        static void Read(StreamReader from, ConcurrentQueue<string> to)
        {
            new Thread(() =>
            {
                try { for (string line; (line = from.ReadLine()) != null;) to.Enqueue(line); }
                catch (Exception) { /* the process ended */ }
            }) { IsBackground = true, Name = "python engine reader" }.Start();
        }

        public void Hello(Action<string> reply) => Send(new Request { cmd = "hello" }, reply);
        public void Start(string scenario, int seed, Action<string> reply) => Send(new Request { cmd = "start", scenario = scenario, seed = seed }, reply);
        public void Start(string[] heroes, string[] enemies, string biome, int seed, Action<string> reply) =>
            Send(new Request { cmd = "start", heroes = heroes, enemies = enemies, biome = biome ?? "", seed = seed }, reply);
        public void Act(ActionJson action, Action<string> reply) => Send(new Request { cmd = "act", action = action }, reply);
        public void Auto(Action<string> reply) => Send(new Request { cmd = "auto" }, reply);
        public void Walk(string[] dirs, Action<string> reply) => Send(new Request { cmd = "path", dirs = dirs }, reply);
        public void Save(string path, Action<string> reply) => Send(new Request { cmd = "save", path = path }, reply);

        void Send(Request r, Action<string> reply)
        {
            r.id = ++nextId;
            r.dirs ??= Array.Empty<string>();
            r.heroes ??= Array.Empty<string>();
            r.enemies ??= Array.Empty<string>();
            r.action ??= new ActionJson { kind = "", dir = "", ability = "", target = -1, x = -1, y = -1, ally = -1 };
            waiting[r.id] = reply;
            input.WriteLine(JsonUtility.ToJson(r));
        }

        /// Hand the answers that came in to whoever asked; Python's own log lines go to the console.
        /// `error` hears a failed request (its message) or the process dying.
        public void Pump(Action<string> error)
        {
            while (logs.TryDequeue(out var l)) Debug.Log("[python] " + l);
            while (answers.TryDequeue(out var a))
            {
                Head h;
                try { h = JsonUtility.FromJson<Head>(a); }
                catch (Exception) { Debug.LogWarning("[python] not an answer: " + a); continue; }
                if (!waiting.Remove(h.id, out var reply)) continue;
                if (h.ok) reply(a);
                else error(h.error);
            }
            if (waiting.Count > 0 && !Alive)
            {
                waiting.Clear();
                error("the Python process ended (see [python] lines in the console)");
            }
        }

        public void Dispose()
        {
            try { input?.Close(); } catch (Exception) { }
            try { if (Alive && !process.WaitForExit(300)) process.Kill(); } catch (Exception) { }
            process?.Dispose();
        }
    }

    /// The answers of tools/serve.py, for JsonUtility.
    [Serializable]
    public class LiveStartJson
    {
        public BattleJson battle;
        public ActionJson[] legal;
        public ReachJson[] reach;
        public ResultJson result;
    }

    [Serializable]
    public class LiveTurnJson
    {
        public StepJson[] steps;
        public ActionJson[] legal;
        public ReachJson[] reach;
        public ResultJson result;
    }

    /// A cell the active unit can walk to this turn, the way there, and whether it draws a blow.
    [Serializable]
    public class ReachJson
    {
        public int x, y;
        public string[] path;
        public bool risky;
    }
}
