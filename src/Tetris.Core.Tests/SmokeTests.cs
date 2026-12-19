using Xunit;

namespace Tetris.Core.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void CoreInfoExposesExpectedConstants()
    {
        Assert.Equal("Tetris.Core", CoreInfo.EngineName);
        Assert.Equal(1, CoreInfo.ProtocolVersion);
    }
}
