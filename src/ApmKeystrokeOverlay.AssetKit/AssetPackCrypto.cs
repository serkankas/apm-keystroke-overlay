using System.Security.Cryptography;

namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// AES-256-GCM encrypt/decrypt for asset pack containers. This is a deterrent, not real DRM — the
/// key ships inside both compiled apps, so anyone determined enough can extract it. The point is
/// to stop a non-programmer designer from renaming the file to .zip or opening it in a hex editor
/// and poking around (see 03_worklog.md: "rastgele şeyler deneyip bulmasın"). Real protection is
/// the future per-license online activation system (01_discussion.md) — this just keeps casual
/// tinkering out until then. Shared between the main app (decrypt on import/render) and the Asset
/// Pack Editor (encrypt on export), so both must stay in sync — see AssetPackStore.
/// </summary>
internal static class AssetPackCrypto
{
    // Not a secret in the cryptographic sense (see summary above) — just needs to match on both
    // sides. Regenerating this invalidates every previously-exported .apkg file.
    private static readonly byte[] Key = Convert.FromBase64String("UT9FRInEcR9eSDg9E/b8c7rcEEfffFkuvjoeLBhUr4c=");

    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static byte[] Encrypt(byte[] plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(Key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        var output = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, output, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, output, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, output, NonceSize + TagSize, ciphertext.Length);
        return output;
    }

    public static byte[] Decrypt(byte[] blob)
    {
        if (blob.Length < NonceSize + TagSize)
        {
            throw new InvalidDataException("Asset pack file is corrupt or not a valid .apkg.");
        }

        var nonce = blob.AsSpan(0, NonceSize);
        var tag = blob.AsSpan(NonceSize, TagSize);
        var ciphertext = blob.AsSpan(NonceSize + TagSize);
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(Key, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }
}
