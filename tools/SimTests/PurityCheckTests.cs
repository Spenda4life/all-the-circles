using System;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;

namespace AllTheCircles.Tests;

// Runs tools/check-sim-purity.sh so `dotnet test` also guards the engine-free folders (issue 22).
// Needs bash: on Linux it is on PATH; on Windows, Git Bash. Without one the tests are ignored, not failed.
public class PurityCheckTests
{
    static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "tools", "check-sim-purity.sh")))
                return dir.FullName;
        throw new InvalidOperationException("tools/check-sim-purity.sh not found above the test directory");
    }

    static string Bash()
    {
        if (!OperatingSystem.IsWindows()) return "bash";
        // Git Bash, not WSL's System32 bash (which would not understand Windows paths).
        foreach (var env in new[] { "ProgramFiles", "ProgramW6432", "LocalAppData" })
        {
            var baseDir = Environment.GetEnvironmentVariable(env);
            if (string.IsNullOrEmpty(baseDir)) continue;
            foreach (var rel in new[] { @"Git\bin\bash.exe", @"Programs\Git\bin\bash.exe" })
            {
                var p = Path.Combine(baseDir, rel);
                if (File.Exists(p)) return p;
            }
        }
        return null;
    }

    static (int code, string output) Run(string root)
    {
        var bash = Bash();
        if (bash == null) Assert.Ignore("Git Bash not found; run tools/check-sim-purity.sh by hand.");
        var psi = new ProcessStartInfo(bash)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(Path.Combine(RepoRoot(), "tools", "check-sim-purity.sh"));
        psi.ArgumentList.Add(root);
        Process p;
        try { p = Process.Start(psi); }
        catch (System.ComponentModel.Win32Exception) { Assert.Ignore("bash not available"); return default; }
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, stdout.Result + stderr);
    }

    static string Fixture()
    {
        var root = Path.Combine(Path.GetTempPath(), "purity-" + Guid.NewGuid().ToString("N"));
        foreach (var d in new[] { "sim", Path.Combine("game", "Audio"), "tools" })
        {
            Directory.CreateDirectory(Path.Combine(root, d));
            File.WriteAllText(Path.Combine(root, d, "Clean.cs"), "using System;\n// the Godot layer converts these\nclass Clean { }\n");
        }
        // Build output of a tool is not source: a generated file there must not trip the check.
        Directory.CreateDirectory(Path.Combine(root, "tools", "X", "obj"));
        File.WriteAllText(Path.Combine(root, "tools", "X", "obj", "Gen.cs"), "using " + "Godot;\n");
        return root;
    }

    [Test]
    public void RepositoryIsEngineFree()
    {
        var (code, output) = Run(RepoRoot());
        Assert.That(code, Is.EqualTo(0), output);
    }

    [Test]
    public void CleanFixturePasses()
    {
        var root = Fixture();
        try { Assert.That(Run(root).code, Is.EqualTo(0)); }
        finally { Directory.Delete(root, true); }
    }

    [TestCase("sim")]
    [TestCase("game/Audio")]
    [TestCase("tools/SoundLab")]
    public void PlantedGodotUsingFails(string folder)
    {
        var root = Fixture();
        try
        {
            var dir = Path.Combine(root, folder);
            Directory.CreateDirectory(dir);
            // CRLF, as a Windows checkout might have it.
            File.WriteAllText(Path.Combine(dir, "Planted.cs"), "using " + "Godot;\r\nclass Planted { }\r\n");
            var (code, output) = Run(root);
            Assert.That(code, Is.EqualTo(1), output);
            Assert.That(output, Does.Contain("Planted.cs"));
        }
        finally { Directory.Delete(root, true); }
    }
}
