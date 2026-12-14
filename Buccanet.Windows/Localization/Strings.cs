using System.Globalization;
using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;
using Microsoft.Windows.ApplicationModel.Resources;

namespace Buccanet.Windows.Localization;

/// <summary>
/// The string catalogue: every sentence the person reads comes from Strings/&lt;language&gt;/Resources.resw, in
/// English and French. XAML takes its strings through x:Uid; code asks here by key.
/// </summary>
public static class Strings
{
    private static readonly ResourceLoader Loader = new();

    /// <summary>The person's regional format, for times, dates and numbers.</summary>
    public static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Get(string key) => Loader.GetString(key);

    public static string Format(string key, params object[] args) => string.Format(Culture, Get(key), args);

    /// <summary>A counted string: the stem's One or Many form as the language counts, formatted with the arguments.</summary>
    public static string Plural(string stem, long count, params object[] args) => Format(Plurals.Key(stem, count, Culture), args);

    public static string Of(Notice notice) => Format(notice.Key, notice.Args.Cast<object>().ToArray());

    /// <summary>The sentence for a failure; its detail goes to the error log.</summary>
    public static string Failure(Exception error)
    {
        ErrorLog.Write(error);
        return Get(Failures.Key(error));
    }
}
