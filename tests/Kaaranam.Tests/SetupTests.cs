using System.Net;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;

namespace Kaaranam.Tests;

public class SetupTests
{
    public static TheoryData<Setup, bool> AllHosts()
    {
        var data = new TheoryData<Setup, bool>();
        foreach (Setup setup in Enum.GetValues<Setup>())
        {
            data.Add(setup, false);
            data.Add(setup, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task Simple_endpoint_works_in_every_setup(Setup setup, bool kestrel)
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings { Setup = setup }, kestrel);

        Reply reply = await app.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", reply.Body);
        Assert.Empty(app.Logs.Kaaranam);
    }
}
