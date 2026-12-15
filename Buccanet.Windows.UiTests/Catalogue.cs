using System.Xml.Linq;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The app's string catalogues as the app ships them, to tell on screen a word that did not come from the catalogue
/// of the language shown: a key shown in place of its text, or an English text left in the French app.
/// </summary>
public static class Catalogue
{
    private static IReadOnlyDictionary<string, string> Load(string language)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Strings", language, "Resources.resw");
        return XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string?)data.Element("value") ?? "");
    }

    /// <summary>The names on screen that are a key of the catalogue, or English text whose French differs.</summary>
    public static List<string> Strays(IEnumerable<string> names, bool french)
    {
        var english = Load("en-US");
        var shown = french ? Load("fr-FR") : english;
        var frenchTexts = french ? shown : new Dictionary<string, string>();
        // A key is a stray only where the catalogue's own text is another word than the key.
        var keys = shown.Where(entry => entry.Value != entry.Key.Split('.')[0]).Select(entry => entry.Key.Split('.')[0]).ToHashSet();
        // English left on screen: a text whose French is another word, and that no French text says as well.
        var frenchWords = frenchTexts.Values.ToHashSet();
        var foreign = english
            .Where(entry => !entry.Value.Contains('{') && entry.Value.Length >= 4 && !frenchWords.Contains(entry.Value))
            .Where(entry => frenchTexts.GetValueOrDefault(entry.Key) is { } fr && fr != entry.Value)
            .Select(entry => entry.Value)
            .ToHashSet();
        return names.Where(name => keys.Contains(name) || foreign.Contains(name)).Distinct().ToList();
    }
}
