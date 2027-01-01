using DafPms.Host;
using DafPms.Modules.Platform.Domain;

namespace DafPms.Unit;

public class PlatformServicesTests
{
    [Fact]
    public void AuditSanitizerRedactsSecretsOmitsBytesAndStripsQueryStrings()
    {
        var changes = new Dictionary<string, object?>
        {
            ["password"] = "Secret123!@#",
            ["accessToken"] = "tok_live_123",
            ["fileBytes"] = new byte[] { 1, 2, 3 },
            ["stream"] = new MemoryStream([4, 5]),
            ["path"] = "/api/v1/files/123?token=leak&foo=bar",
            ["name"] = "Acme Towers"
        };

        var json = AuditSanitizer.Serialize(changes);

        Assert.DoesNotContain("Secret123", json);
        Assert.DoesNotContain("tok_live_123", json);
        Assert.DoesNotContain("token=leak", json);
        Assert.Contains("\"[redacted]\"", json);
        Assert.Contains("\"[omitted:bytes]\"", json);
        Assert.Contains("/api/v1/files/123", json);
        Assert.Contains("Acme Towers", json);
    }

    [Fact]
    public void AuditSuppressesPersonalAndNestedUnstructuredData()
    {
        var marker = Guid.NewGuid().ToString("N");
        var json = AuditSanitizer.Serialize(new Dictionary<string, object?>
        {
            ["email"] = marker,
            ["tin"] = marker,
            ["api-key"] = marker,
            ["details"] = new { Email = marker, Code = marker },
            ["nested"] = new Dictionary<string, object?> { ["verification_code"] = marker }
        });
        Assert.DoesNotContain(marker, json);
    }

    [Fact]
    public void OrganizationRequiresNameAndTinAndUsesNamedTransitions()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentException>(() => Organization.Create("", "TIN-1", now));
        Assert.Throws<ArgumentException>(() => Organization.Create("Acme", "   ", now));

        var org = Organization.Create("  Acme Property  ", " tin-001 ", now);
        Assert.Equal("Acme Property", org.Name);
        Assert.Equal("ACME PROPERTY", org.NormalizedName);
        Assert.Equal("tin-001", org.Tin);
        Assert.Equal("TIN-001", org.NormalizedTin);
        Assert.Equal(OrganizationStatus.Active, org.Status);

        Assert.True(org.Deactivate(now.AddMinutes(1)));
        Assert.False(org.Deactivate(now.AddMinutes(2)));
        Assert.Equal(OrganizationStatus.Deactivated, org.Status);

        Assert.True(org.Reactivate(now.AddMinutes(3)));
        Assert.False(org.Reactivate(now.AddMinutes(4)));
        Assert.Equal(OrganizationStatus.Active, org.Status);
    }

    [Fact]
    public void OrganizationSettingsValidatesCurrencyLanguageAndDisplayName()
    {
        var settings = new OrganizationSettings();
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentException>(() => settings.Apply("", "ETB", "en", "Africa/Addis_Ababa", now));
        Assert.Throws<ArgumentException>(() => settings.Apply("Acme", "ET", "en", "Africa/Addis_Ababa", now));
        Assert.Throws<ArgumentException>(() => settings.Apply("Acme", "ETB", "fr", "Africa/Addis_Ababa", now));
        Assert.Throws<ArgumentException>(() => settings.Apply("Acme", "ETB", "en", "invalid-zone", now));

        settings.Apply("Acme PLC", "etb", "AM", "Africa/Addis_Ababa", now);
        Assert.Equal("Acme PLC", settings.DisplayName);
        Assert.Equal("ETB", settings.DefaultCurrency);
        Assert.Equal("am", settings.DefaultLanguage);
    }

    [Fact]
    public void NumberSequenceNormalizesScopeAndFormatsNumbers()
    {
        Assert.Equal("lease.number", NumberSequence.NormalizeScope("  Lease.Number "));
        Assert.Throws<ArgumentException>(() => NumberSequence.NormalizeScope("bad scope!"));
        Assert.Equal("LSE-000042", NumberSequence.Format("lse", 42, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberSequence.Format("LSE", 1, 0));
    }

    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("https://app.daftech.et", true)]
    [InlineData("*", false)]
    [InlineData("https://*.daftech.et", false)]
    [InlineData("https://app.daftech.et/path", false)]
    [InlineData("https://user@localhost", false)]
    [InlineData("https://localhost/other/..", false)]
    [InlineData("https://app.daftech.et?a=1", false)]
    [InlineData("ftp://app.daftech.et", false)]
    public void StrictCorsOriginValidatorRejectsWildcardsAndMalformedOrigins(string origin, bool expected) =>
        Assert.Equal(expected, CorsConfiguration.IsValidOrigin(origin));
}
