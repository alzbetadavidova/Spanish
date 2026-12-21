using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Spanish.Core;

public record LoadResult<T>(T Value, string? CorruptFileBackupPath);

public interface IFileStore<T>
{
    Task<LoadResult<T>> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(T value, CancellationToken cancellationToken = default);
}

/// <summary>Brings a stored value up to date with the seed, which is otherwise read only when there is no file.</summary>
/// <param name="IsNeeded">Whether the stored value is out of date; the seed is not read otherwise.</param>
/// <param name="Apply">Updates the stored value (first) from the seed (second).</param>
public record SeedUpgrade<T>(Func<T, bool> IsNeeded, Action<T, T> Apply);

/// <summary>
/// Stores a value as JSON. A missing file falls back to the seed (or <c>createEmpty</c>);
/// a corrupt file is moved aside to a timestamped backup. Saves replace the file atomically.
/// </summary>
/// <param name="openSeed">
/// Opens the starter data, or returns null when there is none. A stream rather than a path because on
/// Android the seed is packed into the apk and never exists as a file on disk.
/// </param>
/// <param name="upgrade">Applied to a loaded file; stored by the next save.</param>
public class JsonFileStore<T>(string path, Func<Stream?>? openSeed, Func<T> createEmpty, IClock clock,
    SeedUpgrade<T>? upgrade = null) : IFileStore<T>
    where T : class
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { IgnoreOverridesOfIgnoredProperties } }
    };

    public string Path { get; } = path;

    public async Task<LoadResult<T>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(Path))
        {
            return new LoadResult<T>(await LoadSeedAsync(cancellationToken), null);
        }

        T value;
        try
        {
            value = await ReadAsync(Path, cancellationToken);
        }
        catch (JsonException)
        {
            var backup = $"{Path}.bak-{clock.Now:yyyyMMdd-HHmmss}";
            File.Move(Path, backup, overwrite: true);
            return new LoadResult<T>(await LoadSeedAsync(cancellationToken), backup);
        }

        // Outside the try: a damaged seed must not get the user's good file moved aside.
        if (upgrade is not null && upgrade.IsNeeded(value))
        {
            upgrade.Apply(value, await LoadSeedAsync(cancellationToken));
        }
        return new LoadResult<T>(value, null);
    }

    public async Task SaveAsync(T value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        // Serialize before the first await so the caller can keep mutating the value afterwards.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Options);

        var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        var temp = Path + ".tmp";
        await File.WriteAllBytesAsync(temp, bytes, cancellationToken);
        File.Move(temp, Path, overwrite: true);
    }

    /// <summary>
    /// System.Text.Json reads [JsonIgnore] only from the most derived declaration, so an override such as
    /// <see cref="Noun.Kind"/> would be stored although <see cref="LearnUnit.Kind"/> is ignored. This honors the
    /// attribute from the overridden declaration too, so new overrides can't forget it.
    /// </summary>
    private static void IgnoreOverridesOfIgnoredProperties(JsonTypeInfo typeInfo)
    {
        for (var i = typeInfo.Properties.Count - 1; i >= 0; i--)
        {
            if (typeInfo.Properties[i].AttributeProvider is PropertyInfo property
                && property.GetCustomAttribute<JsonIgnoreAttribute>(inherit: true) is { Condition: JsonIgnoreCondition.Always })
            {
                typeInfo.Properties.RemoveAt(i);
            }
        }
    }

    private async Task<T> LoadSeedAsync(CancellationToken cancellationToken)
    {
        if (openSeed is null)
        {
            return createEmpty();
        }

        await using var seed = openSeed();
        return seed is not null ? await ReadAsync(seed, "The starter data", cancellationToken) : createEmpty();
    }

    private static async Task<T> ReadAsync(string file, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(file);
        return await ReadAsync(stream, file, cancellationToken);
    }

    private static async Task<T> ReadAsync(Stream stream, string name, CancellationToken cancellationToken) =>
        await JsonSerializer.DeserializeAsync<T>(stream, Options, cancellationToken)
        ?? throw new JsonException($"{name} contains no value.");
}
