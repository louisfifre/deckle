using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Movies.Tests;

// The event a failed listing writes: an Error that carries the scope and the
// exception's type, and nothing of the person's (no path, no message).
[Trait("Category", "observability")]
public sealed class FilmListingFailedEventTests
{
    private static readonly MethodInfo Method = typeof(DeckleMoviesSource).GetMethod(nameof(DeckleMoviesSource.FilmListingFailed))!;

    [Fact]
    public void FilmListingFailedIsEventEightAtErrorLevel()
    {
        EventAttribute attribute = Method.GetCustomAttribute<EventAttribute>()!;

        Assert.Equal(8, attribute.EventId);
        Assert.Equal(DeckleMoviesSource.EvtFilmListingFailed, attribute.EventId);
        Assert.Equal(EventLevel.Error, attribute.Level);
    }

    [Fact]
    public void FilmListingFailedCarriesTheScopeAndTheExceptionTypeOnly()
    {
        Assert.Equal("scope,ex_type", string.Join(",", Method.GetParameters().Select(p => p.Name)));
    }

    [Fact]
    public void FilmListingFailedTemplateFollowsTheDoctrineOfItsLevel()
    {
        EventAttribute attribute = Method.GetCustomAttribute<EventAttribute>()!;

        Assert.Null(TemplateDoctrine.Breach(attribute.Level, attribute.Message, Method.GetParameters().Length));
        Assert.Equal("The films could not be listed\nscope={0} | ex_type={1}", attribute.Message);
    }
}
