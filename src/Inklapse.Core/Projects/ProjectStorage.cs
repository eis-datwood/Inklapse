using System.Text.Json;

namespace Inklapse.Core.Projects;

/// <summary>Reads and writes <c>.inklapse</c> project files. Both directions validate, and saving is atomic.</summary>
public static class ProjectStorage
{
    private const long MaxFileBytes = 64 * 1024 * 1024;

    public static void Validate(ProjectFile project) => ProjectValidator.Validate(project);

    public static async Task<ProjectFile> LoadAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        if (stream.Length > MaxFileBytes) throw new InvalidDataException("Project exceeds the 64 MB size limit.");
        var project = await JsonSerializer.DeserializeAsync<ProjectFile>(stream)
            ?? throw new InvalidDataException("The project is empty.");
        Validate(project);
        return project;
    }

    public static async Task SaveAsync(string path, ProjectFile project)
    {
        Validate(project);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                await JsonSerializer.SerializeAsync(stream, project);
                await stream.FlushAsync();
                if (stream.Length > MaxFileBytes) throw new InvalidDataException("Project exceeds the 64 MB size limit.");
            }
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
