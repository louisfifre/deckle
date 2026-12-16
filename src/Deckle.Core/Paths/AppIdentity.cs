using System;

namespace Deckle.Core;

public sealed record AppIdentity
{
    public const string SuiteAppId = "deckle";

    public static AppIdentity Suite { get; } = new(SuiteAppId);

    private static readonly object Gate = new();
    private static AppIdentity _current = Suite;
    private static bool _read;

    private AppIdentity(string id) => Id = id;

    public string Id { get; }

    public bool IsSuiteApp => Id == SuiteAppId;

    public string ResidentMutexName => IsSuiteApp
        ? @"Local\Deckle.Resident"
        : $@"Local\Deckle.{Pascal(Id)}.Resident";

    public static AppIdentity Create(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("An app id must not be empty.", nameof(id));
        foreach (char c in id)
        {
            bool ok = c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-';
            if (!ok)
                throw new ArgumentException(
                    "An app id is lowercase ASCII letters, digits and hyphens: it names a folder and a mutex.", nameof(id));
        }
        if (id[0] == '-' || id[^1] == '-')
            throw new ArgumentException("An app id does not start or end with a hyphen.", nameof(id));
        return id == SuiteAppId ? Suite : new AppIdentity(id);
    }

    public static AppIdentity Current
    {
        get
        {
            lock (Gate)
            {
                _read = true;
                return _current;
            }
        }
    }

    public static void Use(AppIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (Gate)
        {
            if (_read && !ReferenceEquals(_current, identity))
                throw new InvalidOperationException(
                    $"The app identity is already fixed as '{_current.Id}': declare '{identity.Id}' before AppPaths is read.");
            _current = identity;
        }
    }

    private static string Pascal(string id)
    {
        var parts = id.Split('-', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
            parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i][1..];
        return string.Concat(parts);
    }
}
