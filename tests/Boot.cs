using System.Runtime.Loader;
using System.Reflection;

// This bootstrap is only used by the headless checks. Nothing is written to lazer's profile.
internal static class Boot
{
    static int Main(string[] args)
    {
        string game = Path.GetFullPath(args[0]);
        string isolated = Path.Combine(AppContext.BaseDirectory, "sessions", Guid.NewGuid().ToString("N"));
        string mods = Path.Combine(isolated, "rulesets");
        Directory.CreateDirectory(mods);
        File.Copy(Path.GetFullPath(args[1]), Path.Combine(mods, "osu.Game.Rulesets.KeyPulse.dll"));
        Environment.CurrentDirectory = isolated;
        Environment.SetEnvironmentVariable("PATH", game + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            if (string.IsNullOrEmpty(name.Name) || name.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            string file = Path.Combine(name.Name == "osu.Game.Rulesets.KeyPulse" ? mods : game, name.Name + ".dll");
            return File.Exists(file) ? ctx.LoadFromAssemblyPath(file) : null;
        };
        foreach (string mode in new[] { "Mania", "Osu", "Catch", "Taiko" }) Assembly.Load("osu.Game.Rulesets." + mode);
        try { return Checks.Run(isolated, args.Skip(2).ToArray()); }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
}
