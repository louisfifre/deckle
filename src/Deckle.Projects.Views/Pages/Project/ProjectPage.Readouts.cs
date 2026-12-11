namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private void ApplyReadouts(ProjectEntry project)
    {
        ProjectReading? reading = _context.Workspace.Readings.Get(project.Id);
        Readouts.Apply(ReadoutText.Of(reading, _agent, _agentRead));
    }
}
