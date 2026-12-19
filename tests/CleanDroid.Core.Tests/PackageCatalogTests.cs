using System.Text;
using CleanDroid.Core.Adb;
using CleanDroid.Core.Debloat;

namespace CleanDroid.Core.Tests;

public class PackageCatalogTests
{
    [Fact]
    public void Every_package_name_is_valid_and_named()
    {
        Assert.NotEmpty(PackageCatalog.Packages);
        Assert.All(PackageCatalog.Packages, p =>
        {
            Assert.True(AdbOutputParser.IsPackageName(p.Id), p.Id);
            Assert.False(string.IsNullOrWhiteSpace(p.Name), p.Id);
        });
    }

    [Fact]
    public void Lists_never_contain_risky_packages()
        => Assert.All(PackageCatalog.Lists, l => Assert.DoesNotContain(l.Packages, p => p.Risk == PackageRisk.Risky));

    [Fact]
    public void Lists_have_no_duplicates_and_manufacturer_lists_a_name()
    {
        Assert.All(PackageCatalog.Lists, l =>
        {
            Assert.NotEmpty(l.Packages);
            Assert.Equal(l.Packages.Count, l.Packages.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(l.Kind == ListKind.Manufacturer, !string.IsNullOrEmpty(l.Name));
        });
        Assert.Equal(["google", "system", "thirdparty"], PackageCatalog.Lists.Where(l => l.Kind == ListKind.General).Select(l => l.Id));
    }

    [Fact]
    public void Risky_and_optional_packages_explain_themselves_in_both_languages()
        => Assert.All(PackageCatalog.Packages.Where(p => p.Risk != PackageRisk.Recommended), p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.NoteEn), p.Id);
            Assert.False(string.IsNullOrWhiteSpace(p.NoteDe), p.Id);
        });

    [Theory]
    [InlineData("com.google.android.inputmethod.latin")]
    [InlineData("com.google.android.apps.messaging")]
    [InlineData("com.samsung.android.messaging")]
    [InlineData("com.google.android.documentsui")]
    [InlineData("com.android.chrome")]
    public void Known_dangerous_packages_are_risky(string package)
        => Assert.Equal(PackageRisk.Risky, PackageCatalog.Find(package)?.Risk);

    [Fact]
    public void A_list_naming_an_unknown_package_is_rejected()
    {
        const string json = """{"packages":[{"id":"com.a","name":"A","risk":"recommended"}],"lists":[{"id":"x","kind":"general","packages":["com.b"]}]}""";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        Assert.Throws<InvalidDataException>(() => PackageCatalog.Parse(stream));
    }
}
