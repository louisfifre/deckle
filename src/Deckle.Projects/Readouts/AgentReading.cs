using System.Diagnostics;
using Deckle.FolderMap;

namespace Deckle.Projects;

public sealed record AgentEstimate(int Tokens, bool IsTruncated);

public static class AgentReading
{
    public static Task<AgentEstimate?> EstimateAsync(string projectPath, CancellationToken cancellation) =>
        Task.Run(() =>
        {
            var clock = Stopwatch.StartNew();
            MapInventory inventory = MapInventory.Build(projectPath, cancellation);
            if (!inventory.Succeeded) return (AgentEstimate?)null;

            int tokens = inventory.EstimatedStartupTokens;
            DeckleProjectsSource.Log.AgentReadingDone(tokens, inventory.IsTruncated, clock.ElapsedMilliseconds);
            return new AgentEstimate(tokens, inventory.IsTruncated);
        }, cancellation);
}
