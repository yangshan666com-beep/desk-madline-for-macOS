using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace DeskMadeline.Mac;

internal static class MacCelesteInstall
{
    /// <summary>How far above a picked folder to look for the bundle that holds it.</summary>
    const int Depth = 5;

    /// <summary>
    /// The Resources folder of the game the user named, or null when that is not one.
    /// </summary>
    /// <remarks>
    /// A pick can land on the app, on its Contents, on Resources, or on a folder inside them --
    /// the panel lets any of those be chosen -- so every level from the pick upwards is asked in
    /// turn, and the first that holds the game's content is the answer. Asking by content rather
    /// than by name is the point: the mac bundle keeps its launcher in Contents/MacOS, so the
    /// thing a Windows install answers with (Celeste.exe in the same folder as the atlases) is
    /// not there to ask about, and the artwork is what decides.
    /// </remarks>
    internal static string ResourcesAt(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string pick = Path.GetFullPath(path);

        // What the pick itself may be: the app, its Contents, its Resources, the folder the app
        // sits in, or a folder deeper still (Contents/MacOS, Resources/Content/Graphics).
        foreach (string candidate in new[]
        {
            pick,
            Path.Combine(pick, "Contents", "Resources"),
            Path.Combine(pick, "Celeste.app", "Contents", "Resources"),
        })
            if (HoldsContent(candidate)) return candidate;

        // Deeper than that, the bundle is above the pick rather than below it, so climb.
        string level = Path.GetDirectoryName(pick);
        for (int step = 0; step < Depth && !string.IsNullOrEmpty(level); step++)
        {
            string resources = Path.Combine(level, "Contents", "Resources");
            if (HoldsContent(resources)) return resources;
            if (HoldsContent(level)) return level;
            level = Path.GetDirectoryName(level);
        }
        return null;
    }

    /// <summary>Whether a folder holds the artwork the pet reads out of the game.</summary>
    internal static bool HoldsContent(string folder) =>
        !string.IsNullOrWhiteSpace(folder) &&
        File.Exists(Path.Combine(folder, "Content", "Graphics", "Atlases", "Gameplay.meta"));

    internal static List<string> Candidates()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string steam = Path.Combine(home, "Library", "Application Support", "Steam");
        var libraries = new List<string> { steam };
        try
        {
            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match match in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libraries.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        var paths = new List<string>();
        foreach (string library in libraries)
        {
            paths.Add(Path.Combine(library, "steamapps", "common", "Celeste", "Celeste.app", "Contents", "Resources"));
            paths.AddRange(InSteamLibrary(library));
        }
        paths.Add(Path.Combine(home, "Applications", "Celeste.app", "Contents", "Resources"));
        paths.Add("/Applications/Celeste.app/Contents/Resources");
        return paths;
    }

    /// <summary>
    /// Whatever a Steam library calls the game. The folder is named for it, but not always
    /// exactly Celeste -- a reinstall, a beta branch or a hand-moved copy may differ -- so
    /// every folder whose name starts with it is looked in, and the app inside is what counts.
    /// </summary>
    static IEnumerable<string> InSteamLibrary(string library)
    {
        string common = Path.Combine(library, "steamapps", "common");
        string[] games;
        try { games = Directory.GetDirectories(common, "Celeste*"); }
        catch (IOException) { yield break; }
        catch (UnauthorizedAccessException) { yield break; }
        foreach (string game in games)
            yield return Path.Combine(game, "Celeste.app", "Contents", "Resources");
    }
}
