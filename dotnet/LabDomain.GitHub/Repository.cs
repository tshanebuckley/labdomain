using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LabDomain.GitHub;

/// <summary>What a repository holds; never two of these.</summary>
public enum Role { Modules, Templates, Data, Labels }

/// <summary>What GitHub says about a repository. No role: it isn't marked yet.</summary>
public sealed record RepositoryInfo(string Name, bool Private, string Branch, Role? Role);

/// <summary>What a code on a label stands for.</summary>
public sealed record Known(string Graph, string Node, string Study, Item Item);

/// <summary>What went wrong, in words for the person.</summary>
public sealed class GitHubException(string kind, string message) : Exception(message)
{
    /// <summary>GitHub couldn't be reached.</summary>
    public bool Offline => kind == "offline";
    /// <summary>No such repository, or not with this token.</summary>
    public bool Missing => kind == "missing";
    /// <summary>A file was changed by someone else since it was read; nothing was saved.</summary>
    public bool Changed => kind == "changed";
}

/// <summary>
/// A repository on GitHub that holds modules, templates or data. Public ones can be read without a token. The token is
/// the program's to keep; it is only sent to GitHub.
/// </summary>
/// <param name="Name">"owner/name"</param>
/// <param name="Token">A token made for this repository (<see cref="TokenPage"/>), or null.</param>
/// <param name="Cache">A folder for contents that were read, so that they are read once.</param>
/// <param name="Api">Another address than GitHub's own.</param>
public sealed record Repository(string Name, string? Token = null, string? Cache = null, string? Api = null)
{
    public override string ToString() => Name; // (never the token)

    public Task<RepositoryInfo> InfoAsync() => Ask(new() { ["do"] = "info" }, Info);

    /// <summary>Say what it holds. Fails if it holds something else.</summary>
    public Task<RepositoryInfo> MarkAsync(Role role) => Ask(new() { ["do"] = "mark", ["role"] = role.ToString().ToLowerInvariant() }, Info);

    /// <summary>Throws, saying why, if the token can't save there.</summary>
    public Task CheckSaveAsync() => Ask(new() { ["do"] = "can_save" }, _ => true);

    /// <summary>Its files: path, and the hash of the contents (the same as <see cref="Hash"/>).</summary>
    public Task<Dictionary<string, string>> FilesAsync() => Ask(new() { ["do"] = "files" }, r => r.Deserialize<Dictionary<string, string>>()!);

    /// <summary>A file by its path; null: it isn't there.</summary>
    public Task<string?> FileAsync(string path) => Ask(new() { ["do"] = "file", ["path"] = path }, r => r?.GetValue<string>());

    /// <summary>Contents by hash, from the cache if they were read before.</summary>
    public Task<string> ReadAsync(string hash) => Ask(new() { ["do"] = "read", ["hash"] = hash }, r => r!.GetValue<string>());

    /// <summary>What a code on a label stands for, as last pushed by labtrack. Two computers may have given the same code.</summary>
    public Task<List<Known>> LookUpAsync(string code) => Ask(new() { ["do"] = "look_up", ["code"] = code }, r =>
        r!.AsArray().Select(k => new Known((string)k!["graph"]!, (string)k["node"]!, (string)k["study"]!, ReadItem(k["item"]!))).ToList());

    /// <summary>
    /// Save files in one commit (null: remove it). <paramref name="seen"/>: the hash each had when it was read (null: it
    /// wasn't there); if one has changed since, nothing is saved. Returns the new hashes.
    /// </summary>
    public Task<Dictionary<string, string?>> SaveAsync(IReadOnlyDictionary<string, string?> files, string message, IReadOnlyDictionary<string, string?>? seen = null) =>
        Ask(new()
        {
            ["do"] = "save", ["message"] = message,
            ["files"] = JsonSerializer.SerializeToNode(files), ["seen"] = JsonSerializer.SerializeToNode(seen ?? new Dictionary<string, string?>()),
        }, r => r.Deserialize<Dictionary<string, string?>>()!);

    /// <summary>"owner/name" from what a person types or pastes; null: it isn't a repository.</summary>
    public static string? ReadName(string typed) => Native.Call(new() { ["do"] = "repo_name", ["repo"] = typed })?.GetValue<string>();

    /// <summary>GitHub's page to make a token for one repository, filled in.</summary>
    public static string TokenPage(string app, string repo) =>
        Native.Call(new() { ["do"] = "token_page", ["app"] = app, ["repo"] = repo })!.GetValue<string>();

    /// <summary>Git's hash of a text, to compare with <see cref="FilesAsync"/>.</summary>
    public static string Hash(string text) => Native.Call(new() { ["do"] = "hash", ["text"] = text })!.GetValue<string>();

    private Task<T> Ask<T>(JsonObject request, Func<JsonNode?, T> read)
    {
        request["repo"] = Name;
        request["token"] = Token;
        request["cache"] = Cache;
        request["api"] = Api;
        return Task.Run(() => read(Native.Call(request)));
    }

    private static RepositoryInfo Info(JsonNode? r) => new((string)r!["name"]!, (bool)r["private"]!, (string)r["branch"]!,
        r["role"]?.GetValue<string>() is { } role && Enum.TryParse<Role>(role, true, out var known) ? known : null);

    private static Item ReadItem(JsonNode item) =>
        Doc.FromJson(new JsonObject { ["lab"] = 1, ["kind"] = Doc.Labels, ["items"] = new JsonArray(item.DeepClone()) }.ToJsonString()).Items[0];
}

internal static class Native
{
    [DllImport("labdomain")]
    private static extern IntPtr labdomain_call([MarshalAs(UnmanagedType.LPUTF8Str)] string request);
    [DllImport("labdomain")]
    private static extern void labdomain_free(IntPtr reply);

    public static JsonNode? Call(JsonObject request)
    {
        var p = labdomain_call(request.ToJsonString());
        JsonNode reply;
        try { reply = JsonNode.Parse(Marshal.PtrToStringUTF8(p) ?? "{}")!; }
        finally { labdomain_free(p); }
        if (reply["error"]?.GetValue<string>() is { } kind) throw new GitHubException(kind, reply["message"]?.GetValue<string>() ?? kind);
        return reply["ok"];
    }
}
