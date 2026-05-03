using SoulsFormats;
using StudioCore.Application;
using System;
using System.IO;

namespace StudioCore.Editors.SaveEditor;

public enum SaveLoadState
{
    None,
    Loading,
    Loaded,
    Failed
}

public class SaveBank
{
    public ProjectEntry Project;

    public string LoadedFilePath { get; private set; }
    public SL2File LoadedSave { get; private set; }
    public SL2DiagnosticReport DiagnosticReport { get; private set; }
    public SaveLoadState LoadState { get; private set; } = SaveLoadState.None;
    public string LoadError { get; private set; }

    public bool IsLoaded => LoadState == SaveLoadState.Loaded;

    public SaveBank(ProjectEntry project)
    {
        Project = project;
    }

    public bool TryLoad(string path)
    {
        LoadState = SaveLoadState.Loading;
        LoadError = null;
        LoadedFilePath = null;
        LoadedSave = null;
        DiagnosticReport = null;

        try
        {
            if (!File.Exists(path))
            {
                LoadError = $"File not found: {path}";
                LoadState = SaveLoadState.Failed;
                return false;
            }

            if (!BND4.Is(path))
            {
                LoadError = "Not a valid SL2 file (BND4 signature not found).";
                LoadState = SaveLoadState.Failed;
                return false;
            }

            LoadedSave = SL2File.Read(path);
            DiagnosticReport = LoadedSave.Diagnose();
            LoadedFilePath = path;
            LoadState = SaveLoadState.Loaded;
            return true;
        }
        catch (Exception ex)
        {
            LoadError = ex.Message;
            LoadState = SaveLoadState.Failed;
            return false;
        }
    }

    public (bool success, string message) RepairAndSave()
    {
        if (LoadedSave == null)
            return (false, "No save file loaded.");

        try
        {
            int repaired = LoadedSave.RepairChecksums();
            LoadedSave.WriteInPlace();
            DiagnosticReport = LoadedSave.Diagnose();
            return (true, $"Repaired {repaired} slot(s) and saved to {LoadedFilePath}.");
        }
        catch (Exception ex)
        {
            return (false, $"Repair failed: {ex.Message}");
        }
    }

    public (bool success, string message) PatchSteamIdAndSave(long newSteamId)
    {
        if (LoadedSave == null)
            return (false, "No save file loaded.");

        try
        {
            int patched = LoadedSave.PatchSteamId(newSteamId);
            LoadedSave.WriteInPlace();
            DiagnosticReport = LoadedSave.Diagnose();
            return (true, $"Patched Steam ID in {patched} slot(s) and saved to {LoadedFilePath}.");
        }
        catch (Exception ex)
        {
            return (false, $"Steam ID patch failed: {ex.Message}");
        }
    }

    public (bool success, string message) RepairAndPatchSteamIdAndSave(long newSteamId)
    {
        if (LoadedSave == null)
            return (false, "No save file loaded.");

        try
        {
            LoadedSave.PatchSteamId(newSteamId);
            LoadedSave.RepairChecksums();
            LoadedSave.WriteInPlace();
            DiagnosticReport = LoadedSave.Diagnose();
            return (true, $"Patched Steam ID and repaired checksums. Saved to {LoadedFilePath}.");
        }
        catch (Exception ex)
        {
            return (false, $"Repair+patch failed: {ex.Message}");
        }
    }

    public void Unload()
    {
        LoadedFilePath = null;
        LoadedSave = null;
        DiagnosticReport = null;
        LoadState = SaveLoadState.None;
        LoadError = null;
    }
}
