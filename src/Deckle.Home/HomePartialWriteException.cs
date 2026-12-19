namespace Deckle.Home;

// Anytype cannot make a batch of creates, patches and collection updates atomic
public sealed class HomePartialWriteException : Exception
{
    public HomePartialWriteException(
        string message,
        string gesture,
        IReadOnlyList<string> applied,
        string? interrupted,
        IReadOnlyList<string> notApplied,
        Exception inner)
        : base(message, inner)
    {
        Gesture = gesture;
        Applied = applied;
        Interrupted = interrupted;
        NotApplied = notApplied;
    }

    public string Gesture { get; }

    public IReadOnlyList<string> Applied { get; }

    public string? Interrupted { get; }

    public IReadOnlyList<string> NotApplied { get; }

    internal static HomePartialWriteException ForCreate(
        string type,
        IReadOnlyList<string> created,
        string? interrupted,
        IReadOnlyList<string> notAttempted,
        HomeMembershipState membership,
        int total,
        Exception cause)
    {
        var lines = new List<string>
        {
            $"Création interrompue : {created.Count} objet(s) sur {total} déjà créé(s) dans l’espace ; le lot n’est appliqué qu’en partie.",
            "Créés :",
        };
        lines.AddRange(created.Select(item => $"- {type} · {item}"));
        lines.Add(membership switch
        {
            HomeMembershipState.Applied => "Appartenance aux collections : appliquée aux objets créés.",
            HomeMembershipState.Unconfirmed =>
                "Appartenance aux collections : non confirmée ; pose-la avec update (add_to_collections) sur les objets créés, sans les recréer.",
            _ => "Aucune appartenance à des collections n’était demandée.",
        });
        if (interrupted is not null)
            lines.Add($"Échec sur : {interrupted} — la création n’est pas confirmée ; vérifie avec get avant de la refaire.");
        if (notAttempted.Count > 0)
        {
            lines.Add("Jamais tentés :");
            lines.AddRange(notAttempted.Select(item => "- " + item));
        }
        lines.Add("Ne renvoie pas le lot entier : ne crée que ce qui manque.");
        lines.Add("Cause : " + cause.Message);
        return new HomePartialWriteException(
            string.Join("\n", lines), "create", created, interrupted, notAttempted, cause);
    }

    internal static HomePartialWriteException ForUpdate(
        IReadOnlyList<string> applied,
        string? interrupted,
        string? stage,
        IReadOnlyList<string> notAttempted,
        Exception cause)
    {
        var lines = new List<string>
        {
            "Mise à jour interrompue : le lot n’est appliqué qu’en partie.",
        };
        if (applied.Count > 0)
        {
            lines.Add("Appliqués :");
            lines.AddRange(applied.Select(item => "- " + item));
        }
        if (interrupted is not null)
            lines.Add($"Interrompu : {interrupted} (étape : {stage}) — peut être appliqué en partie ; relis-le avec get avant de le modifier de nouveau.");
        if (notAttempted.Count > 0)
        {
            lines.Add("Jamais tentés :");
            lines.AddRange(notAttempted.Select(item => "- " + item));
        }
        lines.Add("Ne renvoie pas le lot entier : un texte ajouté (append_text) serait dupliqué.");
        lines.Add("Cause : " + cause.Message);
        return new HomePartialWriteException(
            string.Join("\n", lines), "update", applied, interrupted, notAttempted, cause);
    }
}

internal enum HomeMembershipState
{
    NotRequested,
    Applied,
    Unconfirmed,
}