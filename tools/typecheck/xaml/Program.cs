// Checks every XAML file of the app against the WinUI metadata: element types, properties, attached properties,
// events, enum values, resource keys and x:Uid keys of the string catalogue.
// Arguments: app folder, compiled app check assembly, Microsoft.WinUI.dll, Microsoft.Windows.SDK.NET.dll,
// WinUI generic.xaml, English Resources.resw.
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var checker = new XamlChecker(args);
var problems = Directory.GetFiles(args[0], "*.xaml", SearchOption.AllDirectories)
    .Where(file => !file.Contains("/obj/") && !file.Contains("/bin/"))
    .Sum(checker.Check);
Console.WriteLine($"{problems} XAML problems");
return problems == 0 ? 0 : 1;

internal sealed partial class XamlChecker
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly string[] Namespaces =
    [
        "Microsoft.UI.Xaml.Controls", "Microsoft.UI.Xaml", "Microsoft.UI.Xaml.Media", "Microsoft.UI.Xaml.Shapes", "Microsoft.UI.Xaml.Documents",
        "Microsoft.UI.Xaml.Input", "Microsoft.UI.Xaml.Controls.Primitives", "Microsoft.UI.Xaml.Media.Animation", "Microsoft.UI.Xaml.Automation",
    ];
    private readonly List<Type> _types;
    private readonly HashSet<string> _keys;
    private readonly HashSet<string> _uids;
    private int _problems;

    public XamlChecker(string[] args)
    {
        var assemblies = new[] { args[1], args[2], args[3] };
        var runtime = Directory.GetFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll");
        var beside = new[] { args[1], args[3] }.SelectMany(path => Directory.GetFiles(Path.GetDirectoryName(path)!, "*.dll")).Concat(AppSdk(args[2]));
        var context = new MetadataLoadContext(new PathAssemblyResolver(runtime.Concat(beside).Concat(assemblies).Distinct()));
        _types = assemblies.Select(context.LoadFromAssemblyPath).SelectMany(Types).ToList();
        _keys = Keys(XDocument.Load(args[4]), args[0]);
        _uids = XDocument.Load(args[5]).Root!.Elements("data").Select(data => (string)data.Attribute("name")!).ToHashSet();
    }

    /// <summary>Every assembly of the Windows App SDK packages, which WinUI types refer to, from the NuGet folder.</summary>
    private static IEnumerable<string> AppSdk(string winui)
    {
        var packages = Directory.GetParent(winui)!.Parent!.Parent!.Parent!.Parent!.FullName;
        return Directory.GetDirectories(packages, "microsoft.windowsappsdk*")
            .SelectMany(package => Directory.GetFiles(package, "*.dll", SearchOption.AllDirectories))
            .Where(dll => dll.Contains("/lib/net") && !dll.Contains("/runtimes/"))
            .GroupBy(Path.GetFileName)
            .Select(group => group.Last());
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partial)
        {
            return partial.Types.OfType<Type>();
        }
    }

    private static HashSet<string> Keys(XDocument generic, string app)
    {
        var keys = generic.Descendants().Select(e => (string?)e.Attribute(X + "Key")).OfType<string>().ToHashSet();
        foreach (var file in Directory.GetFiles(app, "*.xaml", SearchOption.AllDirectories))
        {
            foreach (var key in XDocument.Load(file).Descendants().Select(e => (string?)e.Attribute(X + "Key")).OfType<string>()) keys.Add(key);
        }
        return keys;
    }

    public int Check(string file)
    {
        _problems = 0;
        foreach (var element in XDocument.Load(file, LoadOptions.SetLineInfo).Descendants()) CheckElement(file, element);
        return _problems;
    }

    private void CheckElement(string file, XElement element)
    {
        if (element.Name.LocalName.Contains('.'))
        {
            var parts = element.Name.LocalName.Split('.');
            var owner = Resolve(element.Name.Namespace + parts[0]);
            if (owner is null || !HasMember(owner, parts[1]) && !HasAttached(owner, parts[1])) Problem(file, element, $"unknown property element {element.Name.LocalName}");
            else CheckAssignable(file, element, owner, parts[1]);
            return;
        }
        var type = Resolve(element.Name);
        if (type is null)
        {
            if (element.Name.Namespace != X && element.Name.LocalName != "StaticResource") Problem(file, element, $"unknown type {element.Name}");
            return;
        }
        foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration)) CheckAttribute(file, element, type, attribute);
    }

    private void CheckAttribute(string file, XElement element, Type type, XAttribute attribute)
    {
        if (attribute.Name.Namespace == X)
        {
            if (attribute.Name == X + "Uid" && !_uids.Any(uid => uid.StartsWith(attribute.Value + "."))) Problem(file, element, $"x:Uid {attribute.Value} has no strings");
            return;
        }
        foreach (Match reference in ResourceReference().Matches(attribute.Value))
        {
            var key = reference.Groups[1].Value;
            if (!_keys.Contains(key) && !key.StartsWith("SystemAccentColor") && !key.StartsWith("SystemColor")) Problem(file, element, $"unknown resource {key}");
        }
        var name = attribute.Name.LocalName;
        if (name.Contains('.'))
        {
            var parts = name.Split('.');
            var owner = Resolve(Presentation + parts[0]) ?? _types.FirstOrDefault(t => t.Name == parts[0]);
            if (owner is null || !HasAttached(owner, parts[1])) Problem(file, element, $"unknown attached {name}");
            return;
        }
        if (!HasMember(type, name))
        {
            Problem(file, element, $"{type.Name} has no {name}");
            return;
        }
        CheckEnum(file, element, type, name, attribute.Value);
    }

    /// <summary>A property element takes children its property can hold: a single value of its type, or items of a collection.</summary>
    private void CheckAssignable(string file, XElement element, Type owner, string property)
    {
        if (PropertyType(owner, property) is not { } target || target.FullName == "System.Object" || IsCollection(target)) return;
        foreach (var child in element.Elements())
        {
            if (Resolve(child.Name) is { } type && !target.IsAssignableFrom(type))
            {
                Problem(file, child, $"{type.Name} cannot go in {owner.Name}.{property}, which takes a {target.Name}");
            }
        }
    }

    private static bool IsCollection(Type type) =>
        type.GetInterfaces().Any(i => i.Name.StartsWith("IList") || i.Name.StartsWith("ICollection") || i.Name.StartsWith("IEnumerable"));

    private void CheckEnum(string file, XElement element, Type type, string name, string value)
    {
        if (PropertyType(type, name) is not { IsEnum: true } kind || value.StartsWith('{')) return;
        var members = kind.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.Name).ToHashSet();
        foreach (var part in value.Split(',').Select(part => part.Trim()).Where(part => !members.Contains(part)))
        {
            Problem(file, element, $"{name}=\"{value}\": {part} is not a {kind.Name}");
        }
    }

    private Type? Resolve(XName name)
    {
        if (name.Namespace == Presentation) return Namespaces.Select(ns => _types.FirstOrDefault(t => t.FullName == ns + "." + name.LocalName)).FirstOrDefault(t => t is not null);
        return name.NamespaceName.StartsWith("using:") ? _types.FirstOrDefault(t => t.FullName == name.NamespaceName[6..] + "." + name.LocalName) : null;
    }

    private static bool HasAttached(Type owner, string property) =>
        owner.GetMethod("Set" + property, BindingFlags.Public | BindingFlags.Static) is not null
        || owner.GetProperty(property + "Property", BindingFlags.Public | BindingFlags.Static) is not null;

    private static bool HasMember(Type type, string member)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            const BindingFlags declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            if (t.GetProperty(member, declared) is not null || t.GetEvent(member, declared) is not null) return true;
        }
        return false;
    }

    private static Type? PropertyType(Type type, string member)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.GetProperty(member, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) is { } property) return property.PropertyType;
        }
        return null;
    }

    private void Problem(string file, XElement element, string text)
    {
        _problems++;
        Console.WriteLine($"{Path.GetFileName(file)}:{((System.Xml.IXmlLineInfo)element).LineNumber}: {text}");
    }

    [GeneratedRegex(@"\{(?:StaticResource|ThemeResource) (\w+)\}")]
    private static partial Regex ResourceReference();
}
