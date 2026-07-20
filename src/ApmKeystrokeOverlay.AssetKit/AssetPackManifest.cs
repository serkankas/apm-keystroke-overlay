using System.IO;
using System.Text.Json;

namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// What the standalone Asset Pack Editor exports: a spritesheet's states+frames, independent of
/// any actor position/trigger (those are a Layout concern, set later by whoever places the pack
/// in a scene — see 03_worklog.md "resim editör" business-model split: designers build packs,
/// end users only position/trigger them).
/// </summary>
public sealed class AssetPackManifest
{
    public string Name { get; set; } = "Untitled Pack";
    public List<ActorStateDefinition> States { get; set; } = new();
}

public sealed record LoadedAssetPack(AssetPackManifest Manifest, byte[] SpriteSheetPng);

/// <summary>
/// Reads/writes a single-file, AES-256-GCM-encrypted asset pack container ("*.apkg" by
/// convention — the extension itself doesn't matter, the magic header is what's checked). Bundles
/// the manifest JSON and the spritesheet PNG together so a designer's export is one file, not a
/// PNG+JSON pair a curious user could just open directly. See AssetPackCrypto for the threat model
/// this is (and isn't) meant to cover.
/// </summary>
public static class AssetPackStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly byte[] Magic = "APKG1"u8.ToArray();

    public static void Save(AssetPackManifest manifest, byte[] spriteSheetPng, string path)
    {
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);

        using var envelope = new MemoryStream();
        using (var writer = new BinaryWriter(envelope, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(manifestBytes.Length);
            writer.Write(manifestBytes);
            writer.Write(spriteSheetPng);
        }

        var encrypted = AssetPackCrypto.Encrypt(envelope.ToArray());

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        file.Write(Magic);
        file.Write(encrypted);
    }

    public static LoadedAssetPack Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < Magic.Length || !bytes.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new InvalidDataException($"'{path}' is not a valid asset pack (.apkg) file.");
        }

        var plaintext = AssetPackCrypto.Decrypt(bytes[Magic.Length..]);

        using var envelope = new MemoryStream(plaintext);
        using var reader = new BinaryReader(envelope);
        int manifestLength = reader.ReadInt32();
        var manifestBytes = reader.ReadBytes(manifestLength);
        var pngBytes = reader.ReadBytes((int)(envelope.Length - envelope.Position));

        var manifest = JsonSerializer.Deserialize<AssetPackManifest>(manifestBytes, JsonOptions)
            ?? throw new InvalidDataException($"Asset pack '{path}' manifest deserialized to null.");

        return new LoadedAssetPack(manifest, pngBytes);
    }
}
