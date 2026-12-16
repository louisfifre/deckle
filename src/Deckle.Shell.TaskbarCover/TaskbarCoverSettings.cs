using System.Text.Json.Serialization;

namespace Deckle.Shell.TaskbarCover;

public sealed class TaskbarCoverSettings : IJsonOnDeserialized
{
    public bool Enabled { get; set; } = false;

    public int ApproachDistanceDip { get; set; } = ApproachDistance.DefaultDip;

    public void OnDeserialized() => ApproachDistanceDip = ApproachDistance.Clamp(ApproachDistanceDip);
}
