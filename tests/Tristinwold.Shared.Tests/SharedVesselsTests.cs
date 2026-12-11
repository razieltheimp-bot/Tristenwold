using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>Boats and aircraft lying where they were left: seen by everyone, taken by anyone beside them, and called home by their owners.</summary>
public class SharedVesselsTests
{
    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : string.Equals(o.To, player, StringComparison.OrdinalIgnoreCase))
            .Select(o => o.Message).OfType<T>();

    static Hello Hi(string who, bool knows = true) => new(who, "", Wire.ProtocolVersion, [who], Knows: knows ? [Wire.ChatFeature, Wire.VesselsFeature] : [Wire.ChatFeature]);
    static Moved At(float x, float z) => new("Wizard", null, "hero", x, 0, z, 0, 0, null, 0);
    static Vessel Sky(float x = 500, float z = 40, int rev = 0) => new("someone else", "skyboat", "", "skyboat", x, z, 0, 118, -30, 300, 90, rev);

    static (ServerCore Core, CampaignState State) Start()
    {
        var state = CampaignState.SavedMan();
        var core = new ServerCore(state, Quiet, seed: 1);
        Assert.Contains(Wire.VesselsFeature, To<Welcome>(core.Connect(Hi("Blain")), "Blain").Single().Flags);
        core.Connect(Hi("Chadan"));
        return (core, state);
    }

    [Fact]
    public void A_vessel_left_lying_is_everyones_to_see_and_another_heros_to_take()
    {
        var (core, state) = Start();
        var told = core.Handle("Blain", new VesselAt(Sky()));
        var seen = Assert.Single(Assert.Single(To<Vessels>(told, "Chadan")).All);
        Assert.Equal(("Blain", "skyboat", 500f, null), (seen.Owner, seen.Kind, seen.X, seen.Holder)); // whoever says so, she's the teller's own
        Assert.Empty(core.Handle("Blain", new VesselAt(Sky()))); // said twice, told once

        // Too far off, nobody takes her; beside her, Chadan does, and Blain hears of it.
        core.Handle("Chadan", At(2000, 0));
        Assert.Contains("nowhere near", Assert.Single(To<Notice>(core.Handle("Chadan", new TakeVessel("Blain", "skyboat")), "Chadan")).Text);
        core.Handle("Chadan", At(505, 42));
        var taken = core.Handle("Chadan", new TakeVessel("blain", "skyboat"));
        Assert.Equal("Chadan", Assert.Single(Assert.Single(To<Vessels>(taken, "Chadan")).All).Holder);
        Assert.Contains("Chadan has made off with your skyboat", Assert.Single(To<Notice>(taken, "Blain")).Text);
        Assert.Empty(core.Handle("Blain", new TakeVessel("Blain", "skyboat"))); // her own

        // While she's taken, her owner's word on where she lies is stale.
        Assert.Empty(core.Handle("Blain", new VesselAt(Sky(1, 1))));

        // Left somewhere else: that's where she lies, for everyone, and Blain's told.
        var left = core.Handle("Chadan", new LeaveVessel("Blain", "skyboat", 900, -300, 1, 120, 80));
        var lies = Assert.Single(Assert.Single(To<Vessels>(left, "Blain")).All);
        Assert.Equal((900f, -300f, null, 120.0, 80.0), (lies.X, lies.Z, lies.Holder, lies.Fuel, lies.Hull));
        Assert.Contains("Chadan has left your skyboat", Assert.Single(To<Notice>(left, "Blain")).Text);
        Assert.Empty(core.Handle("Blain", new VesselAt(Sky(1, 1, rev: 0)))); // still stale: she's been moved twice since
        Assert.NotEmpty(core.Handle("Blain", new VesselAt(Sky(910, -300, rev: lies.Rev)))); // heard, and moved by her owner
        Assert.Single(state.Vessels); // kept with the campaign
    }

    [Fact]
    public void Called_home_she_comes_at_once_if_nobodys_in_her_and_otherwise_the_moment_theyre_out()
    {
        var (core, _) = Start();
        core.Handle("Blain", new VesselAt(Sky()));
        var home = Assert.Single(Assert.Single(To<Vessels>(core.Handle("Blain", new CallVessel("skyboat")), "Blain")).All);
        Assert.Equal((118f, -30f), (home.X, home.Z));
        Assert.Empty(core.Handle("Blain", new CallVessel("skyboat"))); // she's home already

        core.Handle("Chadan", At(118, -30));
        Assert.Contains("harbour master", Assert.Single(To<Notice>(core.Handle("Chadan", new TakeVessel("Blain", "skyboat")), "Chadan")).Text); // at her berth she's safe
        core.Handle("Blain", new VesselAt(Sky(500, 40, rev: home.Rev))); // flown out again, and left
        core.Handle("Chadan", At(500, 40));
        core.Handle("Chadan", new TakeVessel("Blain", "skyboat"));
        var called = core.Handle("Blain", new CallVessel("skyboat"));
        var waits = Assert.Single(Assert.Single(To<Vessels>(called, "Blain")).All);
        Assert.True(waits is { Holder: "Chadan", Called: true });
        Assert.Contains("the moment they leave her", Assert.Single(To<Notice>(called, "Blain")).Text);
        Assert.Empty(To<Notice>(called, "Chadan")); // whoever has her isn't warned

        var left = core.Handle("Chadan", new LeaveVessel("Blain", "skyboat", 4000, 4000, 0, 50, 70));
        var back = Assert.Single(Assert.Single(To<Vessels>(left, "Chadan")).All);
        Assert.Equal((118f, -30f, null, false), (back.X, back.Z, back.Holder, back.Called)); // not where they left her: home
        Assert.Contains("gone without you", Assert.Single(To<Notice>(left, "Chadan")).Text);
        Assert.Contains("come home as you ordered", Assert.Single(To<Notice>(left, "Blain")).Text);
    }

    [Fact]
    public void Whoever_took_her_leaving_the_game_leaves_her_where_they_were_and_an_owner_away_is_told_later()
    {
        var (core, state) = Start();
        core.Handle("Blain", new VesselAt(Sky()));
        core.Handle("Chadan", At(500, 40));
        core.Handle("Chadan", new TakeVessel("Blain", "skyboat"));
        core.Disconnect("Blain");
        core.Handle("Chadan", At(1500, 700));
        core.Disconnect("Chadan");
        var lies = Assert.Single(state.Vessels);
        Assert.Equal((1500f, 700f, null), (lies.X, lies.Z, lies.Holder));
        Assert.Contains(state.Mail["Blain"], m => m.Contains("Chadan has left your skyboat"));
        // Back again, Blain's game is told where she is.
        Assert.Equal(1500f, Assert.Single(Assert.Single(To<Vessels>(core.Connect(Hi("Blain")), "Blain")).All).X);
    }

    [Fact]
    public void An_owner_back_in_her_has_her_and_nonsense_changes_nothing()
    {
        var (core, state) = Start();
        core.Connect(Hi("Old", knows: false));
        core.Handle("Blain", new VesselAt(Sky()));
        core.Handle("Chadan", At(500, 40));
        core.Handle("Chadan", new TakeVessel("Blain", "skyboat"));
        Assert.Empty(Assert.Single(To<Vessels>(core.Handle("Blain", new VesselGone("skyboat")), "Chadan")).All); // the two at once: she's her owner's
        Assert.Empty(core.Handle("Chadan", new LeaveVessel("Blain", "skyboat", 1, 1, 0, 1, 1)));

        Assert.Empty(core.Handle("Old", new VesselAt(Sky())));
        Assert.Empty(core.Handle("Blain", new VesselAt(Sky() with { Kind = "wheelbarrow" })));
        Assert.Empty(core.Handle("Blain", new VesselAt(Sky() with { X = float.NaN })));
        Assert.Empty(core.Handle("Chadan", new TakeVessel("Nobody", "skyboat")));
        Assert.Empty(core.Handle("Chadan", new CallVessel("skyboat")));
        Assert.Empty(state.Vessels);
        Assert.Empty(To<Vessels>(core.Connect(Hi("Older", knows: false)), "Older"));

        var word = (Vessels)Wire.Decode(Wire.Encode(new Vessels([Sky() with { Holder = "Chadan", Called = true }])));
        Assert.True(word.All.Single() is { Holder: "Chadan", Called: true, HomeX: 118 });
    }

    [Fact]
    public void A_guarded_vessel_isnt_taken_while_a_guard_stands_and_killing_them_for_her_is_told_to_everyone()
    {
        var (core, state) = Start();
        core.Handle("Blain", new VesselAt(Sky() with { Guards = "Nell|6;Tom|4;Wat|3" })); // a skyboat holds one guard, whatever a game says
        Assert.Equal("Nell|6", Assert.Single(state.Vessels).Guards);
        core.Handle("Chadan", At(505, 42));
        var refused = core.Handle("Chadan", new TakeVessel("Blain", "skyboat"));
        Assert.Contains("Nell is guarding her for Blain", Assert.Single(To<Notice>(refused, "Chadan")).Text);
        Assert.Null(Assert.Single(state.Vessels).Holder);
        Assert.Contains("Nell is guarding", Assert.Single(To<Notice>(core.Handle("Chadan", new TakeVessel("Blain", "skyboat", "Someone Else")), "Chadan")).Text);

        // Over her guard's body: she's taken, her owner hears who died and what's on the killer's head, and so does everyone.
        var taken = core.Handle("Chadan", new TakeVessel("Blain", "skyboat", "nell"));
        var v = Assert.Single(state.Vessels);
        Assert.Equal(("Chadan", null, "Nell|Chadan"), (v.Holder, v.Guards, v.Slain));
        var word = Assert.Single(To<Notice>(taken, "Blain")).Text;
        Assert.Contains("Chadan killed Nell", word);
        Assert.Contains($"{Tristinwold.Gameplay.VesselGuards.Bounty} crowns on Chadan's head", word);
        Assert.Contains(To<Notice>(taken, "Chadan"), n => n.Text.Contains("has killed Blain's people and stolen their skyboat"));

        // Her owner's game has heard: that's forgotten, and not told again.
        Assert.Empty(core.Handle("Chadan", new VesselSeen("skyboat"))); // not his to say
        var seen = core.Handle("Blain", new VesselSeen("skyboat"));
        Assert.Null(Assert.Single(Assert.Single(To<Vessels>(seen, "Blain")).All).Slain);
        Assert.Empty(core.Handle("Blain", new VesselSeen("skyboat")));
    }

    [Fact]
    public void A_killing_her_owner_hasnt_heard_of_yet_waits_for_them()
    {
        var (core, state) = Start();
        core.Handle("Blain", new VesselAt(Sky() with { Guards = "Nell|6" }));
        core.Disconnect("Blain");
        core.Handle("Chadan", At(505, 42));
        core.Handle("Chadan", new TakeVessel("Blain", "skyboat", "Nell"));
        core.Handle("Chadan", new LeaveVessel("Blain", "skyboat", 900, -300, 1, 120, 80));
        Assert.Equal("Nell|Chadan", Assert.Single(state.Vessels).Slain); // still there when she's left lying
        var back = core.Connect(Hi("Blain"));
        Assert.Equal("Nell|Chadan", Assert.Single(Assert.Single(To<Vessels>(back, "Blain")).All).Slain);
        Assert.Contains(To<Notice>(back, "Blain"), n => n.Text.Contains("Chadan killed Nell"));
    }

    [Fact]
    public void A_taken_vessel_is_followed_wherever_shes_taken_for_her_owners_map()
    {
        var (core, state) = Start();
        core.Handle("Blain", new VesselAt(Sky()));
        core.Handle("Chadan", At(505, 42));
        core.Handle("Chadan", new TakeVessel("Blain", "skyboat"));
        Assert.Empty(To<Vessels>(core.Handle("Chadan", At(520, 42)), "Blain")); // not for every step
        var far = core.Handle("Chadan", At(1500, -700));
        var beacon = Assert.Single(Assert.Single(To<Vessels>(far, "Blain")).All);
        Assert.Equal((1500f, -700f, "Chadan"), (beacon.X, beacon.Z, beacon.Holder));
        Assert.Empty(To<Vessels>(far, "Chadan")); // her owner's alone to know
        Assert.Equal(1500f, Assert.Single(state.Vessels).X);
        // Someone who's taken nothing moves nobody's beacon.
        Assert.Empty(To<Vessels>(core.Handle("Blain", At(0, 0)), "Blain"));
    }
}
