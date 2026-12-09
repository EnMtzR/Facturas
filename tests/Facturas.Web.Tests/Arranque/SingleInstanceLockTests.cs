using Facturas.Web.Hosting;

namespace Facturas.Web.Tests.Arranque;

public sealed class SingleInstanceLockTests
{
    [Fact]
    public void A_second_instance_cannot_acquire_the_lock_while_the_first_one_lives()
    {
        var name = $@"Local\Facturas-test-{Guid.NewGuid():N}";
        using (var first = SingleInstanceLock.TryAcquire(name))
        {
            Assert.NotNull(first);

            var second = SingleInstanceLock.TryAcquire(name);

            Assert.Null(second);
        }

        using var afterRelease = SingleInstanceLock.TryAcquire(name);

        Assert.NotNull(afterRelease);
    }
}
