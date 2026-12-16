using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "regression")]
public sealed class CrashRelaunchPolicyRegressionTests
{
    [Fact]
    public void An_exit_through_Process_Kill_is_not_a_crash()
    {
        Assert.False(CrashRelaunchPolicy.IsCrash(-1));
    }

    [Fact]
    public void A_startup_that_could_not_finish_is_relaunched_like_a_crash()
    {
        Assert.True(CrashRelaunchPolicy.IsCrash(CrashRelaunchPolicy.StartupFailedExitCode));
        Assert.NotEqual(-1, CrashRelaunchPolicy.StartupFailedExitCode);
    }

    [Fact]
    public void The_failure_status_next_to_the_kill_code_is_still_a_crash()
    {
        Assert.True(CrashRelaunchPolicy.IsCrash(unchecked((int)0xFFFFFFFE)));
    }
}
