using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NetLab.Engine;

/// <summary>Ein veröffentlichtes GitHub-Release. Die Klasse öffnet selbst keine Verbindung.</summary>
public sealed record ReleaseStand(
    Version Version,
    string Tag,
    string Notizen,
    string? SetupUrl,
    string? ZipUrl,
    string? SetupSha256,
    string? ZipSha256);

public static class ReleasePruefung
{
    public const string Repo = "willigering/NetLab";
    public const string ApiUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public const string SetupName = "NetLab-Setup.exe";
    public const string ZipName = "NetLab-Windows.zip";

    public static Version? VersionAusTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var treffer = Regex.Match(tag.Trim(), @"^[vV]?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?(?:[-+].*)?$");
        if (!treffer.Success) return null;
        int Teil(int index) => treffer.Groups[index].Success ? int.Parse(treffer.Groups[index].Value) : 0;
        try { return new Version(Teil(1), Teil(2), Teil(3)); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static bool IstNeuer(Version? entfernt, Version? lokal)
    {
        if (entfernt == null) return false;
        if (lokal == null) return true;
        static Version Normal(Version version) => new(version.Major, Math.Max(version.Minor, 0), Math.Max(version.Build, 0));
        return Normal(entfernt) > Normal(lokal);
    }

    public static string Anzeige(Version version) =>
        version.Major + "." + Math.Max(version.Minor, 0) + "." + Math.Max(version.Build, 0);

    public static ReleaseStand? AusJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        JsonDocument dokument;
        try { dokument = JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
        using (dokument)
        {
            var wurzel = dokument.RootElement;
            if (wurzel.ValueKind != JsonValueKind.Object) return null;
            if (IstWahr(wurzel, "draft") || IstWahr(wurzel, "prerelease")) return null;
            var tag = Text(wurzel, "tag_name") ?? "";
            var version = VersionAusTag(tag);
            if (version == null) return null;

            var dateien = new List<(string Name, string Url, string? Hash)>();
            if (wurzel.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = Text(asset, "name");
                    var url = Text(asset, "browser_download_url");
                    if (name == null || url == null) continue;
                    dateien.Add((name, url, HashAusDigest(Text(asset, "digest"))));
                }
            }

            var body = Text(wurzel, "body") ?? "";
            var setup = dateien.FirstOrDefault(datei => datei.Name.Equals(SetupName, StringComparison.OrdinalIgnoreCase));
            var zip = dateien.FirstOrDefault(datei => datei.Name.Equals(ZipName, StringComparison.OrdinalIgnoreCase));
            return new ReleaseStand(
                version,
                tag,
                KurzeNotizen(body),
                setup.Url,
                zip.Url,
                setup.Hash ?? HashAusText(body, SetupName),
                zip.Hash ?? HashAusText(body, ZipName));
        }
    }

    public static string? HashAusText(string? text, string? dateiname)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var hex = new Regex(@"(?<![0-9a-fA-F])[0-9a-fA-F]{64}(?![0-9a-fA-F])");
        if (dateiname != null)
        {
            foreach (var zeile in text.Split('\n'))
            {
                if (zeile.Contains(dateiname, StringComparison.OrdinalIgnoreCase) && hex.Match(zeile) is { Success: true } treffer)
                    return treffer.Value.ToLowerInvariant();
            }
        }
        return null;
    }

    public static string Sha256(byte[] daten) => Convert.ToHexString(SHA256.HashData(daten)).ToLowerInvariant();

    static string KurzeNotizen(string text)
    {
        var bereinigt = text.Replace("\r\n", "\n").Trim();
        bereinigt = Regex.Replace(bereinigt, @"^#{1,6}\s*", "", RegexOptions.Multiline);
        bereinigt = bereinigt.Replace("**", "");
        return bereinigt.Length <= 500 ? bereinigt : bereinigt[..500].TrimEnd() + " …";
    }

    static string? HashAusDigest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest)) return null;
        const string prefix = "sha256:";
        if (!digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var hash = digest[prefix.Length..].Trim().ToLowerInvariant();
        return Regex.IsMatch(hash, "^[0-9a-f]{64}$") ? hash : null;
    }

    static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.String ? wert.GetString() : null;

    static bool IstWahr(JsonElement element, string name) =>
        element.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.True;
}
