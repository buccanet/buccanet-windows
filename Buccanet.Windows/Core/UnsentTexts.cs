namespace Buccanet.Windows.Core;

/// <summary>The texts a room took with it when the person left it or was removed: its title, when it has one, and the texts.</summary>
public sealed record UnsentTexts(string? Title, string[] Texts);
