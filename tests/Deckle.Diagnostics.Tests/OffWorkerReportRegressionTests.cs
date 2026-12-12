using Xunit;

namespace Deckle.Diagnostics.Tests;

// A sink's reports leave its worker on the pool, and reach the log in the
// order the worker asked for them: a slow first report never lets the second
// one pass it, so an incident never closes before it opens.
[Trait("Category", "regression")]
public sealed class OffWorkerReportRegressionTests
{
    [Fact]
    public void Reports_run_in_the_order_they_were_asked_for()
    {
        var order = new List<int>();
        using var done = new CountdownEvent(2);

        OffWorkerReport.Run(onWorker: true, () =>
        {
            Thread.Sleep(100);
            lock (order) order.Add(1);
            done.Signal();
        });
        OffWorkerReport.Run(onWorker: true, () =>
        {
            lock (order) order.Add(2);
            done.Signal();
        });

        Assert.True(done.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(new[] { 1, 2 }, order);
    }

    [Fact]
    public void A_report_that_throws_does_not_stop_the_next_one()
    {
        using var ran = new ManualResetEventSlim();

        OffWorkerReport.Run(onWorker: true, () => throw new InvalidOperationException("a report that fails"));
        OffWorkerReport.Run(onWorker: true, ran.Set);

        Assert.True(ran.Wait(TimeSpan.FromSeconds(5)));
    }
}
