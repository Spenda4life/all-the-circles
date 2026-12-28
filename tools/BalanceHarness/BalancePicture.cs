using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>
/// The balance picture every sim report comes with (owner's ask, 2026-12-22): who wins all, two-circle and one-circle fights
/// against the goals, and how the fights split between the two kinds. Written as an SVG by hand, so it needs no package; a
/// browser on the machine (Chrome, Chromium or Edge) turns it into a PNG for a phone.
/// </summary>
static class BalancePicture
{
    /// <summary>One bar: the first jet's share of the fights and the goal for it (null: none set).</summary>
    public sealed record Bar(string Name, string Note, float Share, float? Goal);
    /// <summary>One block of bars. The split is counts of two-circle, one-circle and unclear first turns; null leaves it out.</summary>
    public sealed record Panel(string Title, string Note, IReadOnlyList<Bar> Bars, (int Two, int One, int Unclear)? Split);

    const string A = "#257de0", B = "#f47230", Ink = "#191919", Muted = "#666666";
    const string TwoFill = "#4a4a4a", OneFill = "#9a9a9a", UnclearFill = "#dddddd"; // greys: the split is not about either jet
    const int Width = 1000, Left = 50, Wide = Width - 2 * Left, BarHigh = 44;

    public static string Svg(string title, string note, string a, string b, IReadOnlyList<Panel> panels)
    {
        var s = new StringBuilder();
        float y = 72;
        Text(s, Left, y, title, 36, Ink, bold: true);
        y += 36;
        Text(s, Left, y, note, 22, Muted);
        y += 32;
        float x = Left;
        foreach (var (fill, name) in new[] { (A, Cap(a)), (B, Cap(b)) })
        {
            s.AppendLine($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"22\" height=\"22\" rx=\"4\" fill=\"{fill}\"/>");
            Text(s, x + 32, y + 20, name, 24, Ink);
            x += 90 + name.Length * 13;
        }
        s.AppendLine($"<rect x=\"{F(x + 8)}\" y=\"{F(y - 3)}\" width=\"4\" height=\"28\" fill=\"{Ink}\"/>");
        Text(s, x + 24, y + 20, "Goal", 24, Ink);
        y += 34;
        for (int k = 0; k < panels.Count; k++)
        {
            var p = panels[k];
            y += k == 0 ? 48 : 84;
            Text(s, Left, y, p.Title, 28, Ink, bold: true);
            y += 32;
            Text(s, Left, y, p.Note, 21, Muted);
            y += 6;
            foreach (var bar in p.Bars)
            {
                y += 44;
                Heading(s, y, bar.Name, bar.Note);
                y += 16;
                Fills(s, y, (bar.Share, A), (1f - bar.Share, B));
                if (bar.Goal is float mark) Goal(s, y, mark);
                y += BarHigh + 30;
                Text(s, Left, y, Pct(bar.Share), 24, Ink);
                if (bar.Goal is float goal) Text(s, Left + Wide * goal, y, $"goal {goal * 100f:0}/{100f - goal * 100f:0}", 21, Muted, "middle");
                Text(s, Left + Wide, y, Pct(1f - bar.Share), 24, Ink, "end");
            }
            if (p.Split is { } split && split.Two + split.One + split.Unclear > 0)
            {
                float n = split.Two + split.One + split.Unclear, two = split.Two / n, one = split.One / n;
                y += 50;
                Heading(s, y, "How the fights went", "the goals need about as many of each kind");
                y += 16;
                Fills(s, y, (two, TwoFill), (one, OneFill), (1f - two - one, UnclearFill));
                y += BarHigh + 30;
                Text(s, Left, y, $"Two-circle {Pct(two)}", 24, Ink);
                Text(s, Left + Wide, y, $"One-circle {Pct(one)}{(split.Unclear > 0 ? $", unclear {Pct(1f - two - one)}" : "")}", 24, Ink, "end");
            }
        }
        y += 44;
        Text(s, Left, y, "Wins are shares of decided fights. The kind of fight is the way round both jets turned in the 6 s after the first pass.", 17, Muted);
        y += 34;
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{F(y)}\" viewBox=\"0 0 {Width} {F(y)}\" font-family=\"Inter, 'Segoe UI', Arial, sans-serif\">\n"
             + $"<rect width=\"{Width}\" height=\"{F(y)}\" fill=\"#ffffff\"/>\n{s}</svg>\n";
    }

    /// <summary>
    /// The SVG as a PNG beside it, drawn by a browser found on this machine (or named in CHROME). Null, with a line saying so,
    /// when there is none: the SVG is the picture, the PNG only its copy for a chat.
    /// </summary>
    public static string Png(string svgPath)
    {
        string browser = Browsers().FirstOrDefault(File.Exists);
        if (browser == null) { Console.Error.WriteLine("no Chrome, Chromium or Edge found (set CHROME to one): the picture is the .svg only"); return null; }
        string png = Path.GetFullPath(Path.ChangeExtension(svgPath, ".png"));
        string svg = File.ReadAllText(svgPath);
        int at = svg.IndexOf("height=\"", StringComparison.Ordinal) + 8;
        int high = (int)MathF.Ceiling(float.Parse(svg[at..svg.IndexOf('"', at)], CultureInfo.InvariantCulture));
        string profile = Directory.CreateTempSubdirectory("balance-picture").FullName;
        try
        {
            File.Delete(png);
            var start = new ProcessStartInfo(browser) { RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var arg in new[] { "--headless", "--disable-gpu", "--hide-scrollbars", $"--user-data-dir={profile}", $"--window-size={Width},{high}", $"--screenshot={png}" }) start.ArgumentList.Add(arg);
            if (OperatingSystem.IsLinux() && Environment.UserName == "root") start.ArgumentList.Add("--no-sandbox"); // Chrome refuses to start as root without it; the page is our own file
            start.ArgumentList.Add(new Uri(Path.GetFullPath(svgPath)).AbsoluteUri);
            using var run = Process.Start(start);
            run.OutputDataReceived += (_, _) => { };
            run.ErrorDataReceived += (_, _) => { };
            run.BeginOutputReadLine();
            run.BeginErrorReadLine();
            if (!run.WaitForExit(30000)) run.Kill(true);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Console.Error.WriteLine($"{browser}: {e.Message}"); }
        finally { try { Directory.Delete(profile, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } } // the browser may still hold a file
        if (File.Exists(png)) return png;
        Console.Error.WriteLine($"{browser} drew no PNG: the picture is the .svg only");
        return null;
    }

    static IEnumerable<string> Browsers()
    {
        if (Environment.GetEnvironmentVariable("CHROME") is { Length: > 0 } named) yield return named;
        foreach (var name in new[] { "google-chrome", "chromium", "chromium-browser", "microsoft-edge" }) yield return $"/usr/bin/{name}";
        foreach (var root in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            yield return Path.Combine(Environment.GetFolderPath(root), "Google", "Chrome", "Application", "chrome.exe");
            yield return Path.Combine(Environment.GetFolderPath(root), "Microsoft", "Edge", "Application", "msedge.exe");
        }
    }

    static void Fills(StringBuilder s, float y, params (float Share, string Fill)[] parts)
    {
        float x = Left;
        foreach (var (share, fill) in parts)
        {
            float w = Wide * share;
            if (w > 3f) s.AppendLine($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w - 3f)}\" height=\"{BarHigh}\" rx=\"4\" fill=\"{fill}\"/>");
            x += w;
        }
    }

    static void Goal(StringBuilder s, float y, float goal) =>
        s.AppendLine($"<rect x=\"{F(Left + Wide * goal - 3.5f)}\" y=\"{F(y - 8)}\" width=\"4\" height=\"{BarHigh + 16}\" fill=\"{Ink}\"/>");

    static void Heading(StringBuilder s, float y, string name, string note) =>
        s.AppendLine($"<text x=\"{Left}\" y=\"{F(y)}\" font-size=\"24\" fill=\"{Ink}\"><tspan font-weight=\"600\">{Escape(name)}</tspan><tspan dx=\"14\" font-size=\"20\" fill=\"{Muted}\">{Escape(note)}</tspan></text>");

    static void Text(StringBuilder s, float x, float y, string text, int size, string fill, string anchor = "start", bool bold = false) =>
        s.AppendLine($"<text x=\"{F(x)}\" y=\"{F(y)}\" font-size=\"{size}\" fill=\"{fill}\" text-anchor=\"{anchor}\"{(bold ? " font-weight=\"600\"" : "")}>{Escape(text)}</text>");

    static string Pct(float share) => $"{(share * 100f).ToString("0", CultureInfo.InvariantCulture)}%";
    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    static string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
