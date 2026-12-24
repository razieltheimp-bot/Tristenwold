using System.Text.Json;
using System.Text.Json.Serialization;
using Tristinwold.Deviant;

namespace Tristinwold.Shared;

/// <summary>
/// Everything that crosses the wire, one JSON object per line. Each friend runs their own
/// game with their own company; the server only shares the world between them.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
// client -> server
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(AccountRequest), "account_request")]
[JsonDerivedType(typeof(AccountReply), "account_reply")]
[JsonDerivedType(typeof(SaveProgress), "save_progress")]
[JsonDerivedType(typeof(Presence), "presence")]
[JsonDerivedType(typeof(ReportBattle), "report_battle")]
[JsonDerivedType(typeof(HoardRecovered), "hoard_recovered")]
[JsonDerivedType(typeof(Rested), "rested")]
[JsonDerivedType(typeof(ClaimContract), "claim_contract")]
[JsonDerivedType(typeof(AbandonContract), "abandon_contract")]
[JsonDerivedType(typeof(FinishContract), "finish_contract")]
[JsonDerivedType(typeof(LeaveDrop), "leave_drop")]
[JsonDerivedType(typeof(Say), "say")]
[JsonDerivedType(typeof(Whisper), "whisper")]
[JsonDerivedType(typeof(GuildSay), "guild_say")]
[JsonDerivedType(typeof(EncounterStarted), "encounter_started")]
[JsonDerivedType(typeof(CityTrade), "city_trade")]
[JsonDerivedType(typeof(Moved), "moved")]
[JsonDerivedType(typeof(StrikeHero), "strike_hero")]
[JsonDerivedType(typeof(HeroFell), "hero_fell")]
[JsonDerivedType(typeof(SleepSpot), "sleep_spot")]
[JsonDerivedType(typeof(StrikeDeviant), "strike_deviant")]
[JsonDerivedType(typeof(DeviantRoams), "deviant_roams")]
[JsonDerivedType(typeof(StrikeCreature), "strike_creature")]
[JsonDerivedType(typeof(StrikeFoe), "strike_foe")]
[JsonDerivedType(typeof(VesselAt), "vessel_at")]
[JsonDerivedType(typeof(VesselGone), "vessel_gone")]
[JsonDerivedType(typeof(TakeVessel), "take_vessel")]
[JsonDerivedType(typeof(LeaveVessel), "leave_vessel")]
[JsonDerivedType(typeof(CallVessel), "call_vessel")]
[JsonDerivedType(typeof(VesselSeen), "vessel_seen")]
// server -> client
[JsonDerivedType(typeof(Welcome), "welcome")]
[JsonDerivedType(typeof(Rejected), "rejected")]
[JsonDerivedType(typeof(DeviantSnapshot), "deviant_snapshot")]
[JsonDerivedType(typeof(DeviantEvents), "deviant_events")]
[JsonDerivedType(typeof(Board), "board")]
[JsonDerivedType(typeof(Drops), "drops")]
[JsonDerivedType(typeof(Roster), "roster")]
[JsonDerivedType(typeof(Notice), "notice")]
[JsonDerivedType(typeof(Reward), "reward")]
[JsonDerivedType(typeof(KeystoneRevealed), "keystone_revealed")]
[JsonDerivedType(typeof(DeviantAppears), "deviant_appears")]
[JsonDerivedType(typeof(DeviantHunts), "deviant_hunts")]
[JsonDerivedType(typeof(CitySnapshot), "city_snapshot")]
[JsonDerivedType(typeof(Seen), "seen")]
[JsonDerivedType(typeof(HeroStruck), "hero_struck")]
[JsonDerivedType(typeof(HeroSpoils), "hero_spoils")]
[JsonDerivedType(typeof(Sleepers), "sleepers")]
[JsonDerivedType(typeof(WhileAway), "while_away")]
[JsonDerivedType(typeof(Chat), "chat")]
[JsonDerivedType(typeof(ChatHistory), "chat_history")]
[JsonDerivedType(typeof(DeviantHurt), "deviant_hurt")]
[JsonDerivedType(typeof(CreatureHurt), "creature_hurt")]
[JsonDerivedType(typeof(Creatures), "creatures")]
[JsonDerivedType(typeof(FoeStruck), "foe_struck")]
[JsonDerivedType(typeof(Vessels), "vessels")]
public abstract record Message;

// ---- client -> server ----------------------------------------------------------------------

/// <param name="Party">The three front-line characters' names, as this player has them.</param>
/// <param name="Account">Set when playing a character that belongs to an account; <paramref name="Token"/> proves the login.</param>
/// <param name="Knows">What this game understands beyond its protocol version (<see cref="Wire.ChatFeature"/>): the server only sends a game what it can read.</param>
public sealed record Hello(string Player, string Password, int ProtocolVersion, IReadOnlyList<string> Party, string? Account = null, string? Token = null, IReadOnlyList<string>? Knows = null) : Message;

/// <summary>Sent whenever the group moves to another area or changes its line-up.</summary>
public sealed record Presence(string Area, IReadOnlyList<string> Party, int? Level = null) : Message;

public sealed record ReportBattle(BattleReport Report) : Message;

/// <summary>A deviant you brought down was carrying what it took from heroes it killed: it's yours.</summary>
public sealed record HoardRecovered(string From, int Crowns, IReadOnlyDictionary<string, int> Items) : Message;

/// <summary>The group saved or slept; the world advances a day.</summary>
public sealed record Rested : Message;

public sealed record ClaimContract(string ContractId) : Message;
public sealed record AbandonContract(string ContractId) : Message;
/// <summary>Only honoured when the server lets players close their own contracts.</summary>
public sealed record FinishContract(string ContractId) : Message;

public sealed record LeaveDrop(string Area, string Text) : Message;

/// <summary>A line for the world chat, to every company on the server. <paramref name="Bot"/>: said by a player the game plays itself (Vann).</summary>
public sealed record Say(string Text, bool Bot = false) : Message;

/// <summary>A line for one other player only.</summary>
public sealed record Whisper(string To, string Text) : Message;

/// <summary>A line for everyone in this hero's guild: the hall they founded, or the one they've joined.</summary>
public sealed record GuildSay(string Text) : Message;

/// <summary>A fight just started in this company's game. The server says which enemies are deviants.</summary>
public sealed record EncounterStarted(string Area, IReadOnlyList<FormationSlot> Enemies, int? Level = null) : Message;

/// <summary>Something this company did to Tristinwold's economy (sold, bought, delivered, gave): the server does it to the shared city.</summary>
public sealed record CityTrade(Gameplay.CityAction Action) : Message;

/// <summary>
/// Where this player's hero is and what they're doing, a few times a second while it changes, so friends on
/// the same server see them walk by. <paramref name="Look"/> and <paramref name="Avatar"/> say what to draw
/// (the class look and the character page's choices); <paramref name="Clip"/> is the last move performed (a
/// swing, a spell, a jump) and <paramref name="Beat"/> counts them, so each is played once. <paramref name="Hidden"/>:
/// a rogue in the shadows, whom nobody else's game draws. <paramref name="Safe"/>: in a tavern, where nobody's blows
/// land; <paramref name="Down"/>: knocked down. Both only so a hero swinging at them can be told why nothing lands.
/// </summary>
/// <paramref name="Followers"/>: the pets, apprentices and the rest of the company at their heels, so other games draw them too.
/// <paramref name="Gear"/>: what the hero wears, slot by slot ("Head:iron_helm,Cloak:wolf_cloak", as a <see cref="Follower"/>'s), so
/// others see them in it; "" for nothing, null from a game too old to say (drawn in its class's look, as before).
/// <paramref name="Ride"/>: what they're aboard or astride (a skyboat, their ship, a wagon, a dragon), so others see them riding it; null on foot.
public sealed record Moved(string Look, string? Avatar, string Name, float X, float Y, float Z, float Yaw, float Speed, string? Clip, int Beat, bool Hidden = false, bool Safe = false, bool Down = false,
    IReadOnlyList<Follower>? Followers = null, string? Gear = null, Ride? Ride = null, IReadOnlyList<Foe>? Foes = null) : Message;

/// <summary>
/// One of the creatures fighting a hero, as the heroes near them see it (<see cref="Moved.Foes"/>, see
/// <see cref="Wire.FoesFeature"/>): the hero's own game moves it, and says here what it is (<paramref name="Kind"/> as the
/// bestiary names it, <paramref name="Look"/> as the game's bodies are named, how big), what it's called, where it is, how
/// it's moving, what it's doing (<paramref name="Clip"/> and <paramref name="Beat"/>, as a hero's), and what it has left.
/// <paramref name="Id"/> is its name in that game, for blows sent back (<see cref="StrikeFoe"/>); <paramref name="Key"/> its
/// name in every game, if it has one (one of the wild's shared creatures, or a deviant), so a game that has its own copy
/// can put that one away while this one's being fought. <paramref name="Dead"/>: it just fell.
/// </summary>
public sealed record Foe(string Id, string Kind, string Look, string Name, float Size, float X, float Y, float Z, float Yaw, float Speed, double Health, double MaxHealth,
    string? Clip = null, int Beat = 0, bool Dead = false, string? Key = null);

/// <summary>
/// What a hero is riding, as other players see it: <paramref name="Kind"/> says what to draw ("skyboat"; "ship", with
/// ":flying" and ":steam" after it for a ship that flies or has a boiler; "wagon", or "wagon:steam" for the house on
/// wheels; "mount:" and the beast's body, as the game's bodies are named, for a dragon or a horse ridden), and the rest
/// where it is, which way it faces, how fast it's going, what it's called and (a beast) how big. Only to be looked at:
/// nobody else's game steers it, stokes it or stands on it.
/// </summary>
public sealed record Ride(string Kind, float X, float Y, float Z, float Yaw, float Speed = 0, string? Name = null, float Size = 1);

/// <summary>
/// One of a hero's company as other players see it: what it's called, what to draw (<paramref name="Look"/>, as the
/// game's bodies are named, and how big), where it is, and what it's been given to wear (item ids, comma-separated).
/// <paramref name="Kind"/> and <paramref name="Level"/>: what it is (as the bestiary names it) and how far along, so
/// another game can stand it up to guard its hero while they sleep (see <see cref="Gameplay.SleepGuard"/>); null and 0
/// from a game too old to say.
/// </summary>
public sealed record Follower(string Name, string Look, float Size, float X, float Y, float Z, float Yaw, float Speed, string? Gear = null, string? Kind = null, int Level = 0);

/// <summary>
/// This hero's blow landed on another player's hero (any blow, any reason: there's no asking). The harm is worked
/// out here, before the target's own armour and luck; the target's game takes it as they would any other blow.
/// </summary>
public sealed record StrikeHero(string Target, double Damage, DamageKind Kind, Gameplay.AttackKind Attack, bool Crit) : Message;

/// <summary>
/// This hero was put down by another player: what the winner takes. Nothing leaves the loser: the winner gets a copy
/// of everything carried but the gear, the gear's worth in crowns instead (<paramref name="GearCrowns"/>), a purse as
/// full as the loser's (<paramref name="Crowns"/>), and any bounty on the loser's head.
/// </summary>
public sealed record HeroFell(string Killer, IReadOnlyList<SpoilItem> Items, int Crowns, int GearCrowns, int Bounty) : Message;

public sealed record SpoilItem(string Id, int N);

/// <summary>
/// Where this hero would lie if the player left now, and what's on them: sent now and then while it changes. When the
/// player goes, the server leaves their hero there asleep (see <see cref="Sleepers"/>), where it's this spot that
/// counts, not the last step seen: a hero indoors sleeps at the door they came in by, as their save has it.
/// <paramref name="Safe"/>: in a tavern, where nobody fights.
/// </summary>
public sealed record SleepSpot(float X, float Y, float Z, float Yaw, int Crowns, double MaxHealth, bool Safe) : Message;

/// <summary>
/// Harm done to a deviant in this game (by the hero, their company, anything): <paramref name="Share"/> is how much of
/// its whole health it took, 0 to 1, since every game makes a deviant as strong as its own hero needs. The server keeps
/// the one health every game shares; bring it to nothing and it falls, for everyone, and what it carried is the one
/// whose blow did it (see <see cref="DeviantHurt"/>). Only sent to a server with <see cref="Wire.DeviantsFeature"/>.
/// </summary>
public sealed record StrikeDeviant(Guid Id, double Share) : Message;

/// <summary>
/// A deviant that beat this hero has taken to the wilds from here: it walks its own path from now on (from
/// <paramref name="X"/>, <paramref name="Z"/>, by its <paramref name="Seed"/>, out of the lair <paramref name="RaidId"/>
/// if it was a lair's boss), and the server keeps where, so every game sees it in the same place at the same time.
/// Sent again when it runs from a fight and goes to ground somewhere else.
/// </summary>
public sealed record DeviantRoams(Guid Id, double X, double Z, ulong Seed, string? RaidId = null) : Message;

/// <summary>
/// Harm done to one of the wild's creatures in this game (a wolf of a pack, a dragon of a flight): <paramref name="Key"/>
/// is its herd and its place in it ("herd_12_-4#2"), the same in every game, since the land puts its herds in the same
/// places for everyone; <paramref name="Share"/> how much of its whole health it took, 0 to 1. Only sent to a server with
/// <see cref="Wire.CreaturesFeature"/>.
/// </summary>
public sealed record StrikeCreature(string Key, double Share) : Message;

/// <summary>
/// A blow landed on a foe another hero's game moves (see <see cref="Foe"/>): whose it is, its name there, and the blow.
/// That game decides what it does. Only sent to a server with <see cref="Wire.FoesFeature"/>.
/// </summary>
public sealed record StrikeFoe(string Owner, string Id, double Damage, DamageKind Kind, Gameplay.AttackKind Attack, bool Crit) : Message;

// ---- server -> client ----------------------------------------------------------------------

public sealed record Welcome(string Player, string Campaign, IReadOnlyList<string> Flags) : Message;
public sealed record Rejected(string Reason) : Message;

/// <summary>The whole deviant world. Clients replace their copy with it.</summary>
public sealed record DeviantSnapshot(string WorldJson) : Message;
public sealed record DeviantEvents(IReadOnlyList<WorldEvent> Events) : Message;

public sealed record Board(IReadOnlyList<PublicContract> Contracts) : Message;

/// <summary>Notes waiting in an area, sent when a group arrives there.</summary>
public sealed record Drops(string Area, IReadOnlyList<DeadDropView> Notes) : Message;

public sealed record Roster(IReadOnlyList<GroupView> Groups) : Message;

public enum NoticeKind { Chat, Dm, NearMiss, World, Contract, Error, Vann }

/// <summary>Who a chat line is for: everyone, one player, a guild, or the server itself (whoever runs it).</summary>
public enum ChatChannel { World, Whisper, Guild, Server }

/// <summary>
/// One line of chat. <paramref name="From"/> is the player who said it; <paramref name="To"/> who a whisper was for;
/// <paramref name="Guild"/> the guild's name, for a guild line; <paramref name="Bot"/> a player the game plays itself.
/// </summary>
public sealed record ChatLine(ChatChannel Channel, string From, string Text, DateTime At, string? To = null, string? Guild = null, bool Bot = false);

/// <summary>
/// A deviant took harm in somebody's game: how much of its health is left now, 0 to 1, for every game to show on its
/// own body of it. At 0 it's dead, and <paramref name="Killer"/> is whose blow did it.
/// </summary>
public sealed record DeviantHurt(Guid Id, double Health, string? Killer = null) : Message;

/// <summary>
/// One of the wild's creatures took harm in somebody's game (see <see cref="StrikeCreature"/>): how much of it is left, 0 to 1.
/// At 0 it's dead, for everyone, till its herd moves back in, and <paramref name="Killer"/> is whose blow did it.
/// </summary>
public sealed record CreatureHurt(string Key, double Health, string? Killer = null) : Message;

/// <summary>
/// A hero's boat or aircraft, lying where it was left (see <see cref="Wire.VesselsFeature"/>): whose it is, what it is
/// (<paramref name="Kind"/>: "skyboat" or "ship"; <paramref name="Look"/> as a ride is named, "ship:flying:steam"), its name,
/// where it lies, where home is (its berth), and what's in its firebox and left of its hull. <paramref name="Rev"/> counts
/// every time someone other than its owner has moved it, so the owner's stale word can be told from fresh.
/// <paramref name="Holder"/>: who's made off with it, while they're in it. <paramref name="Called"/>: its owner has called
/// it home, and it goes the moment the holder leaves it.
/// </summary>
public sealed record Vessel(string Owner, string Kind, string Name, string Look, float X, float Z, float Yaw, float HomeX, float HomeZ,
    double Fuel = 0, double Hull = 100, int Rev = 0, string? Holder = null, bool Called = false, string? Guards = null, string? Slain = null)
{
    /// <summary>At her own berth: in the harbour master's keeping, where nobody makes off with her (and nobody else's game draws her).</summary>
    [JsonIgnore] public bool AtHome => X == HomeX && Z == HomeZ;
}

/// <summary>A hero's word on where their own vessel lies, nobody in it (see <see cref="Vessel"/>).</summary>
public sealed record VesselAt(Vessel Vessel) : Message;

/// <summary>A hero's own vessel isn't lying anywhere: they're in it, or it's no more.</summary>
public sealed record VesselGone(string Kind) : Message;

/// <summary>Take another hero's vessel, standing beside it.</summary>
public sealed record TakeVessel(string Owner, string Kind, string? Killed = null) : Message;

/// <summary>A vessel's owner has heard which of their guards were killed for her (see <see cref="Vessel.Slain"/>): the server can forget it.</summary>
public sealed record VesselSeen(string Kind) : Message;

/// <summary>Whoever took a vessel has left it: where, and what's left in it.</summary>
public sealed record LeaveVessel(string Owner, string Kind, float X, float Z, float Yaw, double Fuel, double Hull) : Message;

/// <summary>A vessel's owner calls it home: at once if nobody's in it, and otherwise the moment whoever took it leaves it.</summary>
public sealed record CallVessel(string Kind) : Message;

/// <summary>Every hero's vessel as it lies, whenever one changes (see <see cref="Vessel"/>).</summary>
public sealed record Vessels(IReadOnlyList<Vessel> All) : Message;

/// <summary>Another hero struck one of the foes this game moves (see <see cref="StrikeFoe"/>).</summary>
public sealed record FoeStruck(string From, string Id, double Damage, DamageKind Kind, Gameplay.AttackKind Attack, bool Crit) : Message;

/// <summary>Every creature of the wilds hurt or dead just now, sent to a game when it joins, so it brings none back whole that isn't.</summary>
public sealed record Creatures(IReadOnlyList<CreatureHurt> Hurt) : Message;

/// <summary>A chat line, as it's said.</summary>
public sealed record Chat(ChatLine Line) : Message;

/// <summary>What's been said lately, sent to a game when it joins: the world's last lines, and its guild's.</summary>
public sealed record ChatHistory(IReadOnlyList<ChatLine> Lines) : Message;
public sealed record Notice(NoticeKind Kind, string Text, string? From = null) : Message;

/// <summary>Contract pay, in coppers (a hundred to the crown), for the group that finished it.</summary>
public sealed record Reward(string ContractId, int Coppers) : Message;

public sealed record KeystoneRevealed(string Player, string Character) : Message;

/// <summary>Answer to <see cref="EncounterStarted"/>: these enemies are deviants; rename and strengthen them.</summary>
public sealed record DeviantAppears(IReadOnlyList<DeviantSpawn> Spawns) : Message;

/// <summary>Vann sent a deviant after this company: spawn it nearby and let it find them.</summary>
public sealed record DeviantHunts(Guid DeviantId, string Kind, string Species, string BaseForm, BattleModifiers Modifiers, string? Taunt) : Message;

/// <summary>
/// Tristinwold's economy as everyone on the server shares it: stock, prices, the day, events, contracts, the works.
/// Clients replace their copy with it, keeping their own name at the Exchange (renown is each hero's own).
/// <paramref name="Seconds"/> is the city's own clock, so a game can tell how long until the next day.
/// </summary>
public sealed record CitySnapshot(Gameplay.CityEconomy City, double Seconds) : Message;

/// <summary>Another player's hero, where they were last seen. Sent to everyone else whenever a player moves, and to a newcomer for everyone already there.</summary>
public sealed record Seen(string Player, Moved Where) : Message;

/// <summary>Another player's hero struck this one: the target's game takes the blow, if it can.</summary>
public sealed record HeroStruck(string From, double Damage, DamageKind Kind, Gameplay.AttackKind Attack, bool Crit) : Message;

/// <summary>This hero put another player's hero down: what's theirs for it (see <see cref="HeroFell"/>).</summary>
/// <remarks>
/// <paramref name="Level"/> is the beaten hero's level, for the experience it's worth (0 from an older server).
/// <paramref name="Again"/>: beaten again within the hour, so nothing to win, but it's still a fall (and murder, if it was).
/// </remarks>
public sealed record HeroSpoils(string From, IReadOnlyList<SpoilItem> Items, int Crowns, int GearCrowns, int Bounty, int Level = 0, bool Again = false) : Message;

/// <summary>
/// Every player who's gone, asleep where they left: drawn where they stand, shifting about a little, and there to be
/// struck by anyone ready to fight (B). Sent whole to a newcomer and to everyone whenever it changes.
/// </summary>
public sealed record Sleepers(IReadOnlyList<SleeperView> All) : Message;

/// <param name="Health">How much fight is left in them, 0 to 1.</param>
/// <param name="Fallen">Cut down: they lie where they fell until their player comes back.</param>
/// <param name="Guards">The company that was at their heels when they went, standing guard over them (see <see cref="Gameplay.SleepGuard"/>); null for none, or from an older server.</param>
public sealed record SleeperView(string Player, string Name, string Look, string? Avatar, float X, float Y, float Z, float Yaw, double Health, bool Safe, bool Fallen, string? Gear = null,
    IReadOnlyList<SleeperGuard>? Guards = null);

/// <summary>
/// One of a sleeping hero's company, on guard over them: what it's called, what to draw and how big, what it wears,
/// and what it is and how far along (as a <see cref="Follower"/>'s), so each game can stand it up to fight.
/// </summary>
public sealed record SleeperGuard(string Name, string Look, float Size, string? Gear = null, string? Kind = null, int Level = 0);

/// <summary>
/// Back from being away: who went for this hero while they slept, and who cut them down and what that one won by it
/// (a share of the purse, as a copy: nothing left this hero). They wake where they lay all the same.
/// </summary>
public sealed record WhileAway(IReadOnlyList<string> Attackers, string? Killer, int Taken) : Message;

// ---- views (what players may see) ------------------------------------------------------------

public enum ContractStatus { Open, Claimed, Done }

/// <summary>A contract as players see it: no secret.</summary>
public sealed record PublicContract(string Id, string Title, string PostedBy, int Pay, string? Where, ContractStatus Status, string? ClaimedBy);

public sealed record DeadDropView(string From, string Text, int Day);

public sealed record GroupView(string Player, string Area, IReadOnlyList<string> Party, bool Online);

public static class Wire
{
    public const int ProtocolVersion = 14; // 2: the shared city; 3: deviants; 4: their new ranks; 5: players see each other; 6: the new map; 7: longer piers at Tristinwold, and Lu at the sieges; 8: the king's roads cut through the land; 9: spur roads to every trading place; 10: every town's own shops and council; 11: buildings moved apart, Korrin's storehouse, the dock warehouse; 12: council chambers in every town, refuges that grow, more dock thugs; 13: many colonies to a hero, and heroes fighting heroes; 14: heroes left asleep where their players go
    public const int DefaultPort = 7777;
    /// <summary>
    /// A game that knows the chat (<see cref="Chat"/>, <see cref="ChatHistory"/>, <see cref="Whisper"/>, <see cref="GuildSay"/>) says so
    /// in its <see cref="Hello"/>, and a server that has it says so in its <see cref="Welcome"/>'s flags. Neither sends the other what
    /// it can't read, so older games and servers go on as they were.
    /// </summary>
    public const string ChatFeature = "chat1";

    /// <summary>
    /// A server that keeps heroes' chests (see <see cref="Gameplay.HeroChests"/>) says so in its <see cref="Welcome"/>'s flags: it
    /// works out what a break-in is worth and hands it over. Against an older one, a game does that itself.
    /// </summary>
    public const string ChestFeature = "chests1";

    /// <summary>
    /// A server that keeps heroes' chests at the later places too (a hall, a town guild's yard, a hold in the Hells, a
    /// colony on another world: see <see cref="Gameplay.HeroChests.Later"/>) says so in its <see cref="Welcome"/>'s
    /// flags. Against an older one a game keeps those chests in the hero's own save and never sends them up: that
    /// server would refuse them.
    /// </summary>
    public const string MoreChestsFeature = "chests2";

    /// <summary>
    /// A server that can put a hero's lost hall back up as it stood (a <c>hall_restore</c> city action) says so in its
    /// <see cref="Welcome"/>'s flags. Against an older one, a game founds it again instead.
    /// </summary>
    public const string HallFeature = "halls1";

    /// <summary>
    /// A server that keeps more than one hall of a kind for a founder (a second monastery, a third spire: it keeps each
    /// one's number, as it always has a colony's) says so in its <see cref="Welcome"/>'s flags. Against an older one a
    /// game doesn't offer another: that server would file the second under the first one's name. The same server keeps
    /// who stands watch at a hall (a <c>hall_watch</c> city action), so other players see them there.
    /// </summary>
    public const string ManyHallsFeature = "halls2";

    /// <summary>
    /// A server that passes on what heroes ride (<see cref="Moved.Ride"/>) says so in its <see cref="Welcome"/>'s flags, and a game
    /// only tells one that does: an older server would drop it on the way anyway.
    /// </summary>
    public const string RideFeature = "rides1";

    /// <summary>
    /// The shared deviants: a server that keeps their health (<see cref="StrikeDeviant"/>, <see cref="DeviantHurt"/>) and where the
    /// roaming ones walk (<see cref="DeviantRoams"/>) says so in its <see cref="Welcome"/>'s flags, and a game that knows them says so
    /// in its <see cref="Hello"/>. Against an older server a game keeps its deviants to itself, as before.
    /// </summary>
    public const string DeviantsFeature = "deviants2";

    /// <summary>
    /// The wild's creatures shared: a server that keeps their wounds and deaths (<see cref="StrikeCreature"/>, <see cref="CreatureHurt"/>,
    /// <see cref="Creatures"/>) says so in its <see cref="Welcome"/>'s flags, and a game that knows them in its <see cref="Hello"/>. Each
    /// game still moves them itself; only what's been done to them is shared.
    /// </summary>
    public const string CreaturesFeature = "creatures1";

    /// <summary>
    /// The creatures fighting a hero, seen and fought by the heroes near them: a game that knows them says so in its
    /// <see cref="Hello"/> and sends them with where its hero is (<see cref="Moved.Foes"/>); a server that passes them on
    /// (and blows back, <see cref="StrikeFoe"/>, <see cref="FoeStruck"/>) says so in its <see cref="Welcome"/>'s flags.
    /// Against an older server every game's fights are its own to see, as before.
    /// </summary>
    public const string FoesFeature = "foes1";

    /// <summary>
    /// The heroes' boats and aircraft lying where they were left, for others to take, and for their owners to call home
    /// (see <see cref="Vessel"/>): a game that knows them says so in its <see cref="Hello"/>, a server that keeps them in
    /// its <see cref="Welcome"/>'s flags. Against an older server every hero's vessels are their own business, as before.
    /// </summary>
    public const string VesselsFeature = "vessels1";

    /// <summary>
    /// A server that keeps the job board (notices pinned up, taken and handed in: see Gameplay.JobBoard) and the heroes'
    /// shrines and faiths (see Gameplay.Faiths) says so in its <see cref="Welcome"/>'s flags. Against an older server a
    /// game leaves both alone: what it pinned up or raised would only be lost at the next word from the server.
    /// </summary>
    public const string BoardFeature = "board1", FaithFeature = "faith1";
    /// <summary>
    /// The server puts a lost shrine back as its founder last saw it ("faith_restore"), says why a shrine couldn't be
    /// raised, counts a faith's influence and its gods, and takes nobody into a faith or a guild before level 5.
    /// </summary>
    public const string FaithKeepFeature = "faith2";

    /// <summary>
    /// A server's refusal in plain words. A server too old to say which side is behind ("Version mismatch: server speaks
    /// 7, you sent 10. Update the mod.", worded from long ago) is read here and told the right way round.
    /// </summary>
    public static string Explain(string reason)
    {
        var m = System.Text.RegularExpressions.Regex.Match(reason, @"server speaks (\d+), you sent (\d+)");
        return m.Success ? Mismatch(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : reason;
    }

    /// <summary>What to tell a game whose version isn't the server's: which of the two is behind, and what to do about it.</summary>
    public static string Mismatch(int server, int game) => game > server
        ? $"This server is running an older version of Tristinwold than your game (the server is on {server}, your game on {game}). Whoever runs the server needs to update it, or join a server that's up to date."
        : $"Your game is older than this server (your game is on {game}, the server on {server}). Update the game: on Windows, start it again and let it update itself; on a phone or a Mac, download the new version.";
    /// <summary>The most one message may be. A long-played character's save is the big one: see <see cref="BigMessagesFeature"/>.</summary>
    public const int MaxLineBytes = 16 * 1024 * 1024;

    /// <summary>What <see cref="MaxLineBytes"/> was before <see cref="BigMessagesFeature"/>: all a server without that flag takes.</summary>
    public const int OldMaxLineBytes = 4 * 1024 * 1024;

    /// <summary>The most one HTTP request to the gateway may be: a sync carries several messages.</summary>
    public const int MaxBodyBytes = 32 * 1024 * 1024;

    /// <summary>
    /// A server that takes messages up to <see cref="MaxLineBytes"/> (and requests up to <see cref="MaxBodyBytes"/>) says
    /// so in its <see cref="Welcome"/>'s flags. One that doesn't stops at <see cref="OldMaxLineBytes"/>, and dropped
    /// anything bigger without a word: a game whose save had outgrown that joined, was dropped, and joined again, once a
    /// second, for good (Vann-Magus, December 2026). A game now never sends a server more than it takes.
    /// </summary>
    public const string BigMessagesFeature = "big1";

    /// <summary>Room left under a limit for what's wrapped round a message on its way (a sync's own few fields).</summary>
    public const int Headroom = 64 * 1024;

    /// <summary>The most a game sends this server in one message, by its <see cref="Welcome"/>'s flags.</summary>
    public static int MostFor(IReadOnlyList<string>? flags) => flags is not null && flags.Contains(BigMessagesFeature) ? MaxLineBytes : OldMaxLineBytes;

    public static JsonSerializerOptions Options { get; } = new(DeviantJson.Options) { WriteIndented = false };

    public static string Encode(Message message) => JsonSerializer.Serialize(message, Options);

    public static Message Decode(string line) =>
        JsonSerializer.Deserialize<Message>(line, Options) ?? throw new JsonException("empty message");
}
