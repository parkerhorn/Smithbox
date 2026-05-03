using StudioCore.Application;
using System;
using System.Threading.Tasks;

namespace StudioCore.Editors.SaveEditor;

public class SaveData : IDisposable
{
    public ProjectEntry Project;
    public SaveBank Bank;

    public SaveData(ProjectEntry project)
    {
        Project = project;
    }

    public async Task<bool> Setup()
    {
        await Task.Yield();

        Bank = new SaveBank(Project);

        return true;
    }

    public void Dispose()
    {
        Bank = null;
    }
}
