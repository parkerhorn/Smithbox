using System;
using System.Security.Cryptography;
using System.Text;

namespace SoulsFormats;

/// <summary>
/// One decrypted USER_DATA slot from an AC6 SL2 save file.
/// </summary>
public class SL2Entry
{
    private const int IvSize = 16;
    private const int TailPaddingSize = 12;
    private const int ChecksumSize = 16;
    private const int TailSize = TailPaddingSize + ChecksumSize;
    private const int ChecksumBodyStart = 4;
    private const int SectionStringSize = 16;
    private const int SectionHeaderSize = 32;

    public string Name { get; }

    private byte[] _iv;
    private byte[] _decrypted;
    private bool _dirty;

    public SL2Entry(string name, byte[] rawEntryBytes)
    {
        Name = name;

        _iv = new byte[IvSize];
        Buffer.BlockCopy(rawEntryBytes, 0, _iv, 0, IvSize);

        _decrypted = SFUtil.DecryptAC6SL2Entry(rawEntryBytes);
        _dirty = false;
    }

    // ──────────────────────────────────────────────────────────────
    // Validation
    // ──────────────────────────────────────────────────────────────

    public bool IsChecksumValid()
    {
        if (_decrypted.Length < TailSize + ChecksumBodyStart)
            return false;

        byte[] expected = SFUtil.ComputeAC6SL2Checksum(_decrypted);
        int storedOffset = _decrypted.Length - TailSize;
        return expected.AsSpan().SequenceEqual(_decrypted.AsSpan(storedOffset, ChecksumSize));
    }

    public bool HasSteamSection()
    {
        return ScanForSteamSection() >= 0;
    }

    public long? ReadSteamId()
    {
        int offset = ScanForSteamSection();
        if (offset < 0)
            return null;

        return BitConverter.ToInt64(_decrypted, offset + SectionHeaderSize);
    }

    // ──────────────────────────────────────────────────────────────
    // Mutation
    // ──────────────────────────────────────────────────────────────

    public bool PatchSteamId(long newSteamId)
    {
        int offset = ScanForSteamSection();
        if (offset < 0)
            return false;

        byte[] idBytes = BitConverter.GetBytes(newSteamId);
        Buffer.BlockCopy(idBytes, 0, _decrypted, offset + SectionHeaderSize, 8);
        _dirty = true;
        return true;
    }

    public void FixChecksum()
    {
        SFUtil.PatchAC6SL2Checksum(_decrypted);
        _dirty = true;
    }

    /// <summary>
    /// Re-encrypts and returns the raw entry bytes ready to write back into the BND4.
    /// Automatically fixes the checksum if the slot was modified.
    /// </summary>
    public byte[] ToRawBytes()
    {
        if (_dirty)
            SFUtil.PatchAC6SL2Checksum(_decrypted);

        return SFUtil.EncryptAC6SL2Entry(_decrypted, _iv);
    }

    public byte[] GetDecryptedData() => (byte[])_decrypted.Clone();

    // ──────────────────────────────────────────────────────────────
    // Internal helpers
    // ──────────────────────────────────────────────────────────────

    private int ScanForSteamSection()
    {
        for (int i = 0; i < _decrypted.Length - SectionStringSize; i++)
        {
            if (!char.IsAsciiLetter((char)_decrypted[i]))
                continue;

            int nameEnd = Array.IndexOf(_decrypted, (byte)0, i, SectionStringSize);
            if (nameEnd < 0) nameEnd = i + SectionStringSize;
            string sectionName = Encoding.UTF8.GetString(_decrypted, i, nameEnd - i);

            if (!sectionName.Contains("Steam"))
                continue;

            int sizeOffset = i + SectionStringSize;
            if (sizeOffset + 4 >= _decrypted.Length)
                break;

            int dataSize = BitConverter.ToInt32(_decrypted, sizeOffset);
            if (dataSize == 8)
                return i;

            i += SectionHeaderSize + dataSize - 1;
        }
        return -1;
    }
}
