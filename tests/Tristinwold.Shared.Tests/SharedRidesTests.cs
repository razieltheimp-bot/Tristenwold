using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>What a hero rides goes to everyone else with where they are, kept within reason.</summary>
public class SharedRidesTests
{
    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : o.To == player)
            .Select(o => o.Message).OfType<T>();

    static Hello Hi(string who) => new(who, "", Wire.ProtocolVersion, [who], Knows: [Wire.ChatFeature, Wire.RideFeature]);

    [Fact]
    public void A_skyboat_at_the_helm_goes_to_everyone_else_and_the_server_says_it_passes_rides_on()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        Assert.Contains(Wire.RideFeature, To<Welcome>(core.Connect(Hi("Mira")), "Mira").Single().Flags);
        core.Connect(Hi("Dax"));
        var ride = new Ride("skyboat", 10, 40, -5, 1.2f, 18, null);
        var outs = core.Handle("Mira", new Moved("Ranger", null, "Mira", 10, 41.7f, -3.5f, 1.2f, 0, null, 0, Ride: ride));
        var seen = Assert.Single(To<Seen>(outs, "Dax"));
        Assert.Equal(ride, seen.Where.Ride);
        Assert.Empty(To<Seen>(outs, "Mira")); // not back to herself

        // A newcomer sees her aboard at once, and over the wire it comes through whole.
        var late = core.Connect(Hi("Bram"));
        var told = Assert.Single(To<Seen>(late, "Bram"));
        Assert.Equal("skyboat", ((Seen)Wire.Decode(Wire.Encode(told))).Where.Ride?.Kind);

        // On foot again: nothing under her.
        Assert.Null(Assert.Single(To<Seen>(core.Handle("Mira", new Moved("Ranger", null, "Mira", 10, 0, -3, 0, 0, null, 0)), "Dax")).Where.Ride);
    }

    [Fact]
    public void What_a_game_says_it_rides_is_kept_within_reason()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        var huge = new Ride("mount:" + new string('d', 500), 0, 0, 0, 0, 3, new string('n', 300), 1e9f);
        var seen = Assert.Single(To<Seen>(core.Handle("Mira", new Moved("Ranger", null, "Mira", 0, 0, 0, 0, 0, null, 0, Ride: huge)), "Dax"));
        Assert.True(seen.Where.Ride!.Kind.Length <= 60 && seen.Where.Ride.Name!.Length <= 40 && seen.Where.Ride.Size <= 20);
    }

    [Fact]
    public void An_older_game_that_says_nothing_of_rides_is_read_as_on_foot()
    {
        // What an older game sends has no ride in it at all.
        var old = """{"type":"moved","look":"Knight","avatar":null,"name":"Joe","x":1,"y":2,"z":3,"yaw":0,"speed":0,"clip":null,"beat":0}""";
        Assert.Null(((Moved)Wire.Decode(old)).Ride);
    }
}
