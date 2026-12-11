// SPDX-License-Identifier: GPL-2.0-only
using System.Text.RegularExpressions;

namespace AmericasLauncher.Models;

/// <summary>One sidebar item under Launch: a label, a page or runner and an optional pinned version.</summary>
public sealed class SidebarEntry
{
    public string Label { get; set; } = "";
    public string RunnerId { get; set; } = "";

    /// <summary>A git tag or branch of the runner's repository; empty = follow the default branch.</summary>
    public string Version { get; set; } = "";

    /// <summary>The entries the launcher ships with; the user can rename, remove and add to them.</summary>
    public static List<SidebarEntry> Defaults() => new()
    {
        new() { Label = "Larp-CNF", RunnerId = "cnf" },
        new() { Label = "Darner", RunnerId = "nvidia" },
        new() { Label = "FoxHound", RunnerId = "foxhound" },
        new() { Label = "ReVIctory", RunnerId = "revictory" },
        new() { Label = "Vodka", RunnerId = "vodka" },
    };

    /// <summary>
    /// True for text that is safe to hand to git and to use in a folder name: no leading "-" (it would be read
    /// as an option), no "..", and only letters, digits and . _ / -
    /// </summary>
    public static bool IsValidVersion(string version) =>
        Regex.IsMatch(version, @"^(?!-)[A-Za-z0-9._/-]{1,100}$") && !version.Contains("..");
}
