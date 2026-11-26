using Microsoft.JSInterop;

using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

public class SyncFailureClassifierTests
{
    [Theory]
    [InlineData(SyncFailureKind.Offline)]
    [InlineData(SyncFailureKind.NotSignedIn)]
    [InlineData(SyncFailureKind.Network)]
    [InlineData(SyncFailureKind.Server)]
    public void A_SyncException_keeps_its_code(SyncFailureKind kind)
    {
        Assert.Equal(kind, SyncFailureClassifier.Classify(new SyncException(kind, "technique")));
    }

    [Theory]
    [InlineData("[cloud:network] Failed to fetch", SyncFailureKind.Network)]
    [InlineData("[cloud:auth] JWT expired", SyncFailureKind.NotSignedIn)]
    [InlineData("[cloud:rls] row-level security", SyncFailureKind.Server)]
    [InlineData("[cloud:unknown] boom", SyncFailureKind.Server)]
    public void A_tagged_cloud_error_gets_the_matching_code(string message, SyncFailureKind expected)
    {
        Assert.Equal(expected, SyncFailureClassifier.Classify(new JSException(message)));
    }

    [Fact]
    public void An_HTTP_failure_is_a_network_failure()
    {
        Assert.Equal(SyncFailureKind.Network, SyncFailureClassifier.Classify(new HttpRequestException("down")));
    }

    // A6 : une erreur quelconque n'est jamais présentée comme une panne réseau.
    [Fact]
    public void An_unexpected_exception_is_a_server_failure()
    {
        Assert.Equal(SyncFailureKind.Server, SyncFailureClassifier.Classify(new InvalidOperationException("bug")));
    }
}
