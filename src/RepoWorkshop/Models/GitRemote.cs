namespace RepoWorkshop.Models;

/// <summary>A git remote and the URL it fetches from.</summary>
/// <param name="Name">The remote's name, e.g. "origin".</param>
/// <param name="Url">Its fetch URL (https or ssh).</param>
public sealed record GitRemote(string Name, string Url);
