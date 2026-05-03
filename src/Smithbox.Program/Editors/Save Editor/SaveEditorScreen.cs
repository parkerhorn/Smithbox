using Hexa.NET.ImGui;
using SoulsFormats;
using StudioCore.Application;
using StudioCore.Editors.Common;
using StudioCore.Utilities;
using System.Numerics;

namespace StudioCore.Editors.SaveEditor;

public class SaveEditorScreen : EditorScreen
{
    public ProjectEntry Project;
    public SaveBank Bank;

    private string _filePathInput = "";
    private string _steamIdInput = "";
    private string _statusMessage = "";
    private bool _statusIsError = false;

    public SaveEditorScreen(ProjectEntry project)
    {
        Project = project;
        Bank = project.Handler.SaveData?.Bank;
    }

    public string EditorName => "Save Editor";
    public string CommandEndpoint => "save";
    public string SaveType => "Save";
    public string WindowName => "";
    public bool HasDocked { get; set; }

    public void OnGUI(string[] commands)
    {
        if (ImGui.BeginMenuBar())
        {
            FileMenu();
            ImGui.EndMenuBar();
        }

        var dsid = ImGui.GetID("DockSpace_SaveEditor");
        ImGui.DockSpace(dsid, new Vector2(0, 0), ImGuiDockNodeFlags.None);

        DrawFilePanel();
        DrawDiagnosticsPanel();
        DrawRepairPanel();
    }

    private void FileMenu()
    {
        if (ImGui.BeginMenu("File"))
        {
            if (ImGui.MenuItem("Open Save File..."))
                PromptOpenFile();

            if (ImGui.MenuItem("Close", Bank.IsLoaded))
                Bank.Unload();

            ImGui.EndMenu();
        }
    }

    private void DrawFilePanel()
    {
        if (!ImGui.Begin("Save File##SaveEditor_File", UIHelper.GetMainWindowFlags()))
        {
            ImGui.End();
            return;
        }

        ImGui.Text("Save File Path");
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 80 * DPI.UIScale());
        ImGui.InputText("##SaveFilePath", ref _filePathInput, 512);
        ImGui.SameLine();
        if (ImGui.Button("Browse"))
            PromptOpenFile();

        ImGui.SameLine();
        if (ImGui.Button("Load"))
            DoLoad(_filePathInput);

        if (Bank.LoadState == SaveLoadState.Loading)
        {
            ImGui.TextColored(new Vector4(1, 1, 0, 1), "Loading...");
        }
        else if (Bank.LoadState == SaveLoadState.Failed)
        {
            ImGui.TextColored(new Vector4(1, 0.3f, 0.3f, 1), $"Error: {Bank.LoadError}");
        }
        else if (Bank.IsLoaded)
        {
            ImGui.TextColored(new Vector4(0.4f, 1, 0.4f, 1), $"Loaded: {Bank.LoadedFilePath}");
        }

        ImGui.End();
    }

    private void DrawDiagnosticsPanel()
    {
        if (!ImGui.Begin("Diagnostics##SaveEditor_Diag", UIHelper.GetMainWindowFlags()))
        {
            ImGui.End();
            return;
        }

        if (!Bank.IsLoaded)
        {
            ImGui.TextDisabled("No save file loaded.");
            ImGui.End();
            return;
        }

        var report = Bank.DiagnosticReport;

        if (report.HasCorruption)
            ImGui.TextColored(new Vector4(1, 0.3f, 0.3f, 1), $"  {report.CorruptSlotCount} corrupt slot(s) detected");
        else
            ImGui.TextColored(new Vector4(0.4f, 1, 0.4f, 1), "  All slot checksums are valid");

        if (report.HasSteamIdMismatch)
            ImGui.TextColored(new Vector4(1, 0.8f, 0.2f, 1), "  Steam ID mismatch across slots (likely cause of online issues)");
        else if (report.EmbeddedSteamIds.Count == 1)
            ImGui.TextColored(new Vector4(0.4f, 1, 0.4f, 1), $"  Steam ID consistent: {report.EmbeddedSteamIds[0]}");

        ImGui.Separator();
        ImGui.Text("Slot Details");
        ImGui.Separator();

        if (ImGui.BeginTable("##SlotTable", 4,
            ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Slot", ImGuiTableColumnFlags.WidthFixed, 120 * DPI.UIScale());
            ImGui.TableSetupColumn("Checksum", ImGuiTableColumnFlags.WidthFixed, 90 * DPI.UIScale());
            ImGui.TableSetupColumn("Has Steam Section", ImGuiTableColumnFlags.WidthFixed, 130 * DPI.UIScale());
            ImGui.TableSetupColumn("Embedded Steam ID", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableHeadersRow();

            foreach (var slot in report.Slots)
            {
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.Text(slot.Name);

                ImGui.TableSetColumnIndex(1);
                if (slot.ChecksumValid)
                    ImGui.TextColored(new Vector4(0.4f, 1, 0.4f, 1), "OK");
                else
                    ImGui.TextColored(new Vector4(1, 0.3f, 0.3f, 1), "CORRUPT");

                ImGui.TableSetColumnIndex(2);
                ImGui.Text(slot.HasSteamSection ? "Yes" : "No");

                ImGui.TableSetColumnIndex(3);
                ImGui.Text(slot.EmbeddedSteamId.HasValue ? slot.EmbeddedSteamId.Value.ToString() : "-");
            }

            ImGui.EndTable();
        }

        ImGui.End();
    }

    private void DrawRepairPanel()
    {
        if (!ImGui.Begin("Repair##SaveEditor_Repair", UIHelper.GetMainWindowFlags()))
        {
            ImGui.End();
            return;
        }

        bool hasFile = Bank.IsLoaded;

        ImGui.BeginDisabled(!hasFile);

        ImGui.Text("Fix Checksums");
        ImGui.TextDisabled("Recomputes and writes the MD5 checksum for every slot whose checksum is invalid.");
        if (ImGui.Button("Repair Checksums##RepairChecksums"))
        {
            var (ok, msg) = Bank.RepairAndSave();
            SetStatus(msg, !ok);
        }

        ImGui.Separator();

        ImGui.Text("Patch Steam ID");
        ImGui.TextDisabled("Rewrites the Steam ID in every slot that contains a Steam section, then fixes checksums.");
        ImGui.SetNextItemWidth(200 * DPI.UIScale());
        ImGui.InputText("New Steam ID##SteamIdInput", ref _steamIdInput, 32);
        ImGui.SameLine();
        if (ImGui.Button("Patch Steam ID##PatchSteamId"))
        {
            if (long.TryParse(_steamIdInput, out long steamId))
            {
                var (ok, msg) = Bank.RepairAndPatchSteamIdAndSave(steamId);
                SetStatus(msg, !ok);
            }
            else
            {
                SetStatus("Invalid Steam ID. Enter a numeric Steam ID (e.g. 76561198000000000).", true);
            }
        }

        ImGui.Separator();

        ImGui.Text("Repair + Patch (Recommended)");
        ImGui.TextDisabled("Patches Steam ID (if entered) and repairs all checksums in one step.");
        if (ImGui.Button("Repair All##RepairAll"))
        {
            if (!string.IsNullOrWhiteSpace(_steamIdInput) && long.TryParse(_steamIdInput, out long steamId))
            {
                var (ok, msg) = Bank.RepairAndPatchSteamIdAndSave(steamId);
                SetStatus(msg, !ok);
            }
            else
            {
                var (ok, msg) = Bank.RepairAndSave();
                SetStatus(msg, !ok);
            }
        }

        ImGui.EndDisabled();

        if (!string.IsNullOrEmpty(_statusMessage))
        {
            ImGui.Separator();
            var color = _statusIsError
                ? new Vector4(1, 0.3f, 0.3f, 1)
                : new Vector4(0.4f, 1, 0.4f, 1);
            ImGui.TextColored(color, _statusMessage);
        }

        ImGui.End();
    }

    private void PromptOpenFile()
    {
        if (PlatformUtils.Instance.OpenFileDialog("Select AC6 Save File", ["sl2"], out string path))
            DoLoad(path);
    }

    private void DoLoad(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        _filePathInput = path;
        bool ok = Bank.TryLoad(path);
        if (!ok)
            SetStatus($"Failed to load: {Bank.LoadError}", true);
        else
            SetStatus($"Loaded {Bank.DiagnosticReport.Slots.Count} slot(s).", false);
    }

    private void SetStatus(string msg, bool isError)
    {
        _statusMessage = msg;
        _statusIsError = isError;
    }
}
