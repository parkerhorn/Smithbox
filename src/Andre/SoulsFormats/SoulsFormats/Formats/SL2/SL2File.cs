using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SoulsFormats;

/// <summary>
/// AC6 save file (.sl2). Wraps a BND4 archive where each file is one USER_DATA slot.
/// Slots 000-009 are character saves, slot 010 contains global data including the Steam ID.
/// </summary>
public class SL2File
{
    public string FilePath { get; }
    public List<SL2Entry> Entries { get; } = new();

    private BND4 _bnd;

    private SL2File(string path, BND4 bnd)
    {
        FilePath = path;
        _bnd = bnd;

        foreach (BinderFile file in bnd.Files)
        {
            Entries.Add(new SL2Entry(file.Name, file.Bytes.ToArray()));
        }
    }

    public static SL2File Read(string path)
    {
        BND4 bnd = BND4.Read(path);
        return new SL2File(path, bnd);
    }

    // ──────────────────────────────────────────────────────────────
    // Diagnostics
    // ──────────────────────────────────────────────────────────────

    public SL2DiagnosticReport Diagnose()
    {
        var report = new SL2DiagnosticReport();

        foreach (SL2Entry entry in Entries)
        {
            bool checksumOk = entry.IsChecksumValid();
            long? steamId = entry.ReadSteamId();

            report.Slots.Add(new SL2SlotReport
            {
                Name = entry.Name,
                ChecksumValid = checksumOk,
                HasSteamSection = entry.HasSteamSection(),
                EmbeddedSteamId = steamId
            });

            if (!checksumOk)
                report.CorruptSlotCount++;
        }

        report.EmbeddedSteamIds = report.Slots
            .Where(s => s.EmbeddedSteamId.HasValue)
            .Select(s => s.EmbeddedSteamId!.Value)
            .Distinct()
            .ToList();

        return report;
    }

    // ──────────────────────────────────────────────────────────────
    // Repair
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Fixes checksums on every slot whose checksum is currently invalid.
    /// Returns the number of slots that were repaired.
    /// </summary>
    public int RepairChecksums()
    {
        int repaired = 0;
        foreach (SL2Entry entry in Entries)
        {
            if (!entry.IsChecksumValid())
            {
                entry.FixChecksum();
                repaired++;
            }
        }
        return repaired;
    }

    /// <summary>
    /// Patches the Steam ID in every slot that contains a Steam section.
    /// Returns the number of slots that were updated.
    /// </summary>
    public int PatchSteamId(long newSteamId)
    {
        int patched = 0;
        foreach (SL2Entry entry in Entries)
        {
            if (entry.PatchSteamId(newSteamId))
                patched++;
        }
        return patched;
    }

    // ──────────────────────────────────────────────────────────────
    // Write
    // ──────────────────────────────────────────────────────────────

    public void Write(string outputPath)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            _bnd.Files[i].Bytes = new Memory<byte>(Entries[i].ToRawBytes());
        }

        string backupPath = outputPath + ".bak";
        if (!File.Exists(backupPath) && File.Exists(outputPath))
            File.Copy(outputPath, backupPath);

        _bnd.Write(outputPath);
    }

    public void WriteInPlace() => Write(FilePath);
}

public class SL2DiagnosticReport
{
    public List<SL2SlotReport> Slots { get; } = new();
    public int CorruptSlotCount { get; set; }
    public List<long> EmbeddedSteamIds { get; set; } = new();

    public bool HasCorruption => CorruptSlotCount > 0;
    public bool HasSteamIdMismatch => EmbeddedSteamIds.Count > 1;
}

public class SL2SlotReport
{
    public string Name { get; set; }
    public bool ChecksumValid { get; set; }
    public bool HasSteamSection { get; set; }
    public long? EmbeddedSteamId { get; set; }
}
