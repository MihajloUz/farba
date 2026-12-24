using System.Security.Cryptography;
using System.Text;

namespace Palitra.App;

/// <summary>
/// The last ten files opened or saved, newest first, with a small picture of each.
/// Without a folder the list lasts until the app closes.
/// </summary>
public sealed class RecentFiles
{
    private const int Limit = 10;
    private readonly string? _folder;
    private readonly List<string> _paths = [];

    public RecentFiles(string? folder = null)
    {
        _folder = folder;
        Try(() => _paths.AddRange(File.ReadAllLines(ListFile!).Where(l => l.Length > 0).Take(Limit)));
    }

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name.ToLowerInvariant());

    public IReadOnlyList<string> Paths => _paths;
    private string? ListFile => _folder is null ? null : Path.Combine(_folder, "recent.txt");

    /// <summary>The theme picked last: "Light", "Dark", or null to follow the system.</summary>
    public string? Theme
    {
        get
        {
            string? name = null;
            Try(() => name = File.ReadAllText(Path.Combine(_folder!, "theme.txt")).Trim());
            return name is "Light" or "Dark" ? name : null;
        }
        set => Try(() =>
        {
            Directory.CreateDirectory(_folder!);
            File.WriteAllText(Path.Combine(_folder!, "theme.txt"), value ?? "System");
        });
    }

    /// <summary>Where the small picture for a path is kept, or null without a folder.</summary>
    public string? Thumbnail(string path) => _folder is null ? null
        : Path.Combine(_folder, "thumbnails", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..24] + ".png");

    public void Add(string path)
    {
        _paths.Remove(path);
        _paths.Insert(0, path);
        if (_paths.Count > Limit) _paths.RemoveRange(Limit, _paths.Count - Limit);
        Write();
    }

    public void Clear()
    {
        _paths.Clear();
        Write();
        Try(() => Directory.Delete(Path.Combine(_folder!, "thumbnails"), recursive: true));
    }

    private void Write() => Try(() =>
    {
        Directory.CreateDirectory(_folder!);
        File.WriteAllLines(ListFile!, _paths);
    });

    // The list is a convenience. A missing or read-only folder must not get in the way.
    private void Try(Action action)
    {
        if (_folder is null) return;
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
