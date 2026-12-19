using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CleanDroid.Core.Debloat;

/// <summary>How safe removing a package is.</summary>
public enum PackageRisk
{
    /// <summary>Real bloat. Preselected in EasyDebloat.</summary>
    Recommended,

    /// <summary>An app some people use. Listed but not preselected.</summary>
    Optional,

    /// <summary>Can make the phone hard to use (keyboard, SMS, file picker …). Never in an EasyDebloat list; ProDebloat warns.</summary>
    Risky,
}

public enum ListKind
{
    /// <summary>Applies to any Android device.</summary>
    General,

    /// <summary>Apps of one manufacturer.</summary>
    Manufacturer,
}

/// <param name="Id">Package name.</param>
/// <param name="Name">Name people know ("Google Photos").</param>
/// <param name="Risk">How safe removing it is.</param>
/// <param name="NoteEn">What removing it means, English (null when the name says it all).</param>
/// <param name="NoteDe">Same in German.</param>
public sealed record PackageInfo(string Id, string Name, PackageRisk Risk, string? NoteEn, string? NoteDe)
{
    /// <summary>The note in the UI language (German for "de", English otherwise).</summary>
    public string? Note => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? NoteDe ?? NoteEn : NoteEn;
}

/// <param name="Id">"google", "samsung" … (the UI names the general lists by id).</param>
/// <param name="Kind">General or manufacturer list.</param>
/// <param name="Name">Brand name of a manufacturer list.</param>
/// <param name="Packages">The list's packages, in catalog order.</param>
public sealed record DebloatList(string Id, ListKind Kind, string? Name, IReadOnlyList<PackageInfo> Packages);

/// <summary>
/// The package catalog (<c>Debloat/catalog.json</c>, embedded): what each known package is, how safe removing it is,
/// and the EasyDebloat lists. Edit the JSON, not the code; the tests check it.
/// </summary>
public static class PackageCatalog
{
    private static readonly Lazy<(Dictionary<string, PackageInfo> Packages, List<DebloatList> Lists)> s_data = new(Load);

    public static IReadOnlyList<DebloatList> Lists => s_data.Value.Lists;

    public static IReadOnlyCollection<PackageInfo> Packages => s_data.Value.Packages.Values;

    /// <summary>What we know about a package, or null.</summary>
    public static PackageInfo? Find(string package) => s_data.Value.Packages.GetValueOrDefault(package);

    public static DebloatList GetList(string id) => Lists.First(l => l.Id == id);

    internal static (Dictionary<string, PackageInfo> Packages, List<DebloatList> Lists) Parse(Stream json)
    {
        var data = JsonSerializer.Deserialize(json, CatalogJsonContext.Default.CatalogData)
            ?? throw new InvalidDataException("The package catalog is empty.");

        var packages = new Dictionary<string, PackageInfo>(StringComparer.Ordinal);
        foreach (var p in data.Packages)
        {
            packages.Add(p.Id, new PackageInfo(p.Id, p.Name, p.Risk, p.Note?.En, p.Note?.De));
        }

        var lists = data.Lists
            .Select(l => new DebloatList(l.Id, l.Kind, l.Name, l.Packages.Select(id => packages.TryGetValue(id, out var info)
                ? info
                : throw new InvalidDataException($"List {l.Id} names {id}, which isn't in the catalog.")).ToList()))
            .ToList();
        return (packages, lists);
    }

    private static (Dictionary<string, PackageInfo>, List<DebloatList>) Load()
    {
        using var stream = typeof(PackageCatalog).Assembly.GetManifestResourceStream("CleanDroid.Core.catalog.json")
            ?? throw new InvalidOperationException("The package catalog is not embedded.");
        return Parse(stream);
    }
}

internal sealed class CatalogData
{
    public List<CatalogPackage> Packages { get; set; } = [];

    public List<CatalogList> Lists { get; set; } = [];
}

internal sealed class CatalogPackage
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public PackageRisk Risk { get; set; }

    public CatalogNote? Note { get; set; }
}

internal sealed class CatalogNote
{
    public string? En { get; set; }

    public string? De { get; set; }
}

internal sealed class CatalogList
{
    public string Id { get; set; } = "";

    public ListKind Kind { get; set; }

    public string? Name { get; set; }

    public List<string> Packages { get; set; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(CatalogData))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
