using Packmaster.Cards.Aggression;
using Packmaster.Cards.Alignment;
using Packmaster.Cards.AllForOne;
using Packmaster.Cards.Anomaly;
using Packmaster.Cards.Arcana;
using Packmaster.Cards.BardInspire;
using Packmaster.Cards.Basics;
using Packmaster.Cards.Batter;
using Packmaster.Cards.Bellord;
using Packmaster.Cards.BitingCold;
using Packmaster.Cards.Blacksmiths;
using Packmaster.Cards.BoardGame;
using Packmaster.Cards.Bulwark;
using Packmaster.Cards.Claw;
using Packmaster.Cards.Colorless;
using Packmaster.Cards.ContentCreator;
using Packmaster.Cards.CoreSet;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.Defect;
using Packmaster.Cards.DimensionGate;
using Packmaster.Cards.Distortion;
using Packmaster.Cards.Dragonwrath;
using Packmaster.Cards.EnergyAndEcho;
using Packmaster.Cards.EvenOdd;
using Packmaster.Cards.Farmer;
using Packmaster.Cards.Gems;
using Packmaster.Cards.GoddessOfExplosions;
using Packmaster.Cards.GoWithTheFlow;
using Packmaster.Cards.Hermit;
using Packmaster.Cards.HighEnergy;
using Packmaster.Cards.Ironclad;
using Packmaster.Cards.Legacy;
using Packmaster.Cards.MadScience;
using Packmaster.Cards.Marisa;
using Packmaster.Cards.MonsterHunter;
using Packmaster.Cards.Oddities;
using Packmaster.Cards.Orb;
using Packmaster.Cards.Pinnacle;
using Packmaster.Cards.Pixie;
using Packmaster.Cards.Poison;
using Packmaster.Cards.Prismatic;
using Packmaster.Cards.Psychic;
using Packmaster.Cards.Quiet;
using Packmaster.Cards.Replicators;
using Packmaster.Cards.Rimworld;
using Packmaster.Cards.RingOfPain;
using Packmaster.Cards.Rip;
using Packmaster.Cards.Shaman;
using Packmaster.Cards.Silent;
using Packmaster.Cards.Status;
using Packmaster.Cards.Strikes;
using Packmaster.Cards.Summons;
using Packmaster.Cards.Thievery;
using Packmaster.Cards.Transmutation;
using Packmaster.Cards.Utility;
using Packmaster.Cards.Warden;
using Packmaster.Cards.Warlock;
using Packmaster.Cards.Watcher;
using Packmaster.Cards.Weapons;
using Packmaster.Cards.WomanInBlue;

namespace Packmaster.Packs;

public static class PackDefinitions
{
    public const string CoreSetId = "CoreSet";
    public const string QuietId = "Quiet";
    public const string BitingColdId = "BitingCold";
    public const string WarlockId = "Warlock";
    public const string EvenOddId = "EvenOdd";
    public const string HighEnergyId = "HighEnergy";
    public const string BatterId = "Batter";
    public const string EnergyAndEchoId = "EnergyAndEcho";
    public const string ShamanId = "Shaman";
    public const string WardenId = "Warden";
    public const string FarmerId = "Farmer";
    public const string HermitId = "Hermit";
    public const string DistortionId = "Distortion";
    public const string BasicsId = "Basics";
    public const string StrikesId = "Strikes";
    public const string ClawId = "Claw";
    public const string BardInspireId = "BardInspire";
    public const string BellordId = "Bellord";
    public const string UtilityId = "Utility";
    public const string ThieveryId = "Thievery";
    public const string GoddessOfExplosionsId = "GoddessOfExplosions";
    public const string ColorlessId = "Colorless";
    public const string LegacyId = "Legacy";
    public const string AggressionId = "Aggression";
    public const string AlignmentId = "Alignment";
    public const string ArcanaId = "Arcana";
    public const string BlacksmithsId = "Blacksmiths";
    public const string BoardGameId = "BoardGame";
    public const string CreativityId = "Creativity";
    public const string GoWithTheFlowId = "GoWithTheFlow";
    public const string MarisaId = "Marisa";
    public const string PrismaticId = "Prismatic";
    public const string ReplicatorsId = "Replicators";
    public const string MadScienceId = "MadScience";
    public const string GemsId = "Gems";
    public const string OrbId = "Orb";
    public const string SummonsId = "Summons";
    public const string DragonwrathId = "Dragonwrath";
    public const string PsychicId = "Psychic";
    public const string RingOfPainId = "RingOfPain";
    public const string TransmutationId = "Transmutation";
    public const string WeaponsId = "Weapons";
    public const string WomanInBlueId = "WomanInBlue";
    public const string DimensionGateId = "DimensionGate";
    public const string AnomalyId = "Anomaly";
    public const string ContentCreatorId = "ContentCreator";
    public const string MonsterHunterId = "MonsterHunter";
    public const string OdditiesId = "Oddities";
    public const string PinnacleId = "Pinnacle";
    public const string PixieId = "Pixie";
    public const string RimworldId = "Rimworld";
    public const string RipId = "Rip";
    public const string IroncladId = "Ironclad";
    public const string SilentId = "Silent";
    public const string DefectId = "Defect";
    public const string WatcherId = "Watcher";
    public const string AllForOneId = "AllForOne";
    public const string BulwarkId = "Bulwark";
    public const string PoisonId = "Poison";
    public const string StatusId = "Status";

    public static void RegisterAll()
    {
        PackRegistry.Register(new PackDefinition(
            Id: CoreSetId,
            AlwaysInclude: true,
            CardTypes:
            [
                typeof(BackpackSmack),
                typeof(BoosterTutor),
                typeof(DestinyDraw),
                typeof(Flick),
                typeof(MayhemForm),
                typeof(RippedPecs),
                typeof(Showoff),
                typeof(Sideboard),
                typeof(SmithingHammer),
                typeof(Synergize),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: QuietId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Oppressor),
                typeof(IronShield),
                typeof(Shine),
                typeof(GlaiveThrow),
                typeof(Crunch),
                typeof(Lie),
                typeof(Frontflip),
                typeof(HammerThrow),
                typeof(Flail),
                typeof(Wisdom),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BitingColdId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(FrigidBody),
                typeof(Frostburn),
                typeof(FrostedEdge),
                typeof(GrowingAffliction),
                typeof(IceShatter),
                typeof(InsultToInjury),
                typeof(Refrigerate),
                typeof(RelentlessHail),
                typeof(SnowedIn),
                typeof(Subdue),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: WarlockId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AranasiBroodmother),
                typeof(Doomguard),
                typeof(HandOfGulDan),
                typeof(HighPriestessJeklik),
                typeof(MalchezaarsImp),
                typeof(RunedMithrilRod),
                typeof(SeedsOfDestruction),
                typeof(SoulShear),
                typeof(Soulfire),
                typeof(TheSoularium),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: EvenOddId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Battlecry),
                typeof(ElementOfSurprise),
                typeof(Flourish),
                typeof(GammaWard),
                typeof(LeftHook),
                typeof(PrimeDirective),
                typeof(QuickReflex),
                typeof(SwordAndBoard),
                typeof(WindUpBomb),
                typeof(WitzBolt),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: HighEnergyId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Investor),
                typeof(LastResort),
                typeof(LotsOfIronWaves),
                typeof(ManifestMeal),
                typeof(MiracleWorker),
                typeof(MultiTool),
                typeof(StormForm),
                typeof(StruckByATrain),
                typeof(SuperNova),
                typeof(Trash),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BatterId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AvatarBeat),
                typeof(BatterUp),
                typeof(HardCaramel),
                typeof(Homerun),
                typeof(OpenBracket),
                typeof(OptimizedBlur),
                typeof(Tragedy),
                typeof(UltimateHomerun),
                typeof(WideAngle),
                typeof(WindUp),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: EnergyAndEchoId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Crystallize),
                typeof(Discharge),
                typeof(Flashlight),
                typeof(MagnetRise),
                typeof(Overload),
                typeof(Panacher),
                typeof(ShadowStrike),
                typeof(Slowing),
                typeof(TearApart),
                typeof(Voices),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ShamanId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(FieryMantle),
                typeof(FlameBlast),
                typeof(Flare),
                typeof(FreezeAndBurn),
                typeof(Frostfire),
                typeof(FueledByEmbers),
                typeof(IceWall),
                typeof(Pyromastery),
                typeof(ReadTheFlames),
                typeof(SnowMelt),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: WardenId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Anticipation),
                typeof(Crossroads),
                typeof(DivineMight),
                typeof(Enigmancy),
                typeof(ForceBolt),
                typeof(PierceVeil),
                typeof(Prediction),
                typeof(Recurrence),
                typeof(RiskOfBlades),
                typeof(Stall),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: FarmerId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(HarvestBeans),
                typeof(HarvestCarrots),
                typeof(HarvestPotatoes),
                typeof(HarvestRadishes),
                typeof(OutToMarket),
                typeof(PestControl),
                typeof(SoilResiliency),
                typeof(SowTheSeeds),
                typeof(SupplyChain),
                typeof(TillTheEarth),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: HermitId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(DeadOrAlive),
                typeof(Determination),
                typeof(FlashPowder),
                typeof(Glare),
                typeof(Headshot),
                typeof(HoleUp),
                typeof(OverwhelmingPower),
                typeof(Purgatory),
                typeof(Quickdraw),
                typeof(Virtue),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: DistortionId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BurningAct),
                typeof(CursedCircle),
                typeof(Darken),
                typeof(Deconstruct),
                typeof(Deterioration),
                typeof(MindMaze),
                typeof(Rue),
                typeof(Shatter),
                typeof(Srke),
                typeof(Static),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BasicsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BackToBasic),
                typeof(BasicHit),
                typeof(BasicWave),
                typeof(ConjureDefends),
                typeof(FamiliarKit),
                typeof(LoseIt),
                typeof(OckhamsRazor),
                typeof(SimpleTrick),
                typeof(SimplifiedStrike),
                typeof(Simplify),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: StrikesId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Backstrike),
                typeof(DifferentStrikes),
                typeof(LightningStrike),
                typeof(PenaltyStrike),
                typeof(StrikeABargain),
                typeof(StrikeDummyJr),
                typeof(StrikeOfGenius),
                typeof(StrikeOfLuck),
                typeof(StrikeOfMidnight),
                typeof(WorkersStrike),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ClawId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Alclawmize),
                typeof(ClawForOne),
                typeof(CloakAndClaw),
                typeof(Conclawd),
                typeof(InfiniteClaws),
                typeof(MutateClaw),
                typeof(PMClaw),
                typeof(SearingClaw),
                typeof(TalkToTheClaw),
                typeof(TwinClaw),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BardInspireId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(EchoEcho),
                typeof(EnGarde),
                typeof(Heroism),
                typeof(InspiringSong),
                typeof(LifeDrain),
                typeof(MagnumOpus),
                typeof(Shifting),
                typeof(Sift),
                typeof(SplendidForm),
                typeof(ThickOfTheFight),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BellordId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Clang),
                typeof(Cuckoo),
                typeof(Dong),
                typeof(LikeClockwork),
                typeof(Midnight),
                typeof(Reverberation),
                typeof(RingTheBell),
                typeof(SavedByTheBell),
                typeof(TimeOut),
                typeof(VoDo),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: UtilityId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Conjuration),
                typeof(Enrage),
                typeof(Excitement),
                typeof(LayeredDefenses),
                typeof(LesserHex),
                typeof(PlasmaShield),
                typeof(PreemptiveStrike),
                typeof(RareStrike),
                typeof(Replenish),
                typeof(Whispers),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ThieveryId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(CunningPoison),
                typeof(DrainShield),
                typeof(FairTrade),
                typeof(Magnet),
                typeof(MindControl),
                typeof(NullHammer),
                typeof(Smokescreen),
                typeof(StrengthSap),
                typeof(ThieveryMastery),
                typeof(Witchcraft),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: GoddessOfExplosionsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(ChainReaction),
                typeof(Countdown),
                typeof(EveOfDestruction),
                typeof(ExplosiveForm),
                typeof(KillerQueen),
                typeof(Meltdown),
                typeof(MoreExplosions),
                typeof(NuclearFusion),
                typeof(Redshift),
                typeof(WaveMotionCannon),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ColorlessId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AdventurersSword),
                typeof(Bunker),
                typeof(ColorlessMastery),
                typeof(Ghost),
                typeof(LunchBox),
                typeof(Manifest),
                typeof(RealityMaster),
                typeof(Slapstick),
                typeof(ThePrism),
                typeof(VisitAMonastery),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: LegacyId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AcidicSpray),
                typeof(BloodRitual),
                typeof(CaptainsCabin),
                typeof(MassProduction),
                typeof(OverTime),
                typeof(PoisonMastery),
                typeof(ScrapCannon),
                typeof(SlimeSpray),
                typeof(StickStrike),
                typeof(TerrorOfTheSeas),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: AggressionId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Animosity),
                typeof(DarkLance),
                typeof(Decapitate),
                typeof(Epiphany),
                typeof(FuriousAssault),
                typeof(InnerFury),
                typeof(LunaticRage),
                typeof(Slam),
                typeof(TitansStrength),
                typeof(Vindicate),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: AlignmentId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Alignment),
                typeof(Conjunction),
                typeof(Divination),
                typeof(Glimpse),
                typeof(Novile),
                typeof(Opposition),
                typeof(Quincunx),
                typeof(Remember),
                typeof(Square),
                typeof(Trine),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ArcanaId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Death),
                typeof(Justice),
                typeof(Temperance),
                typeof(TheChariot),
                typeof(TheFool),
                typeof(TheHangedMan),
                typeof(TheHermit),
                typeof(TheHierophant),
                typeof(TheSun),
                typeof(TheTower),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BlacksmithsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BlacksmithsShield),
                typeof(CarelessSwing),
                typeof(HeartOfTheForge),
                typeof(MastersStrike),
                typeof(Masterwork),
                typeof(QuickFix),
                typeof(RedHotHammer),
                typeof(ScrapMetal),
                typeof(SetUpShop),
                typeof(SharpeningSheath),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BoardGameId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AllIn),
                typeof(D20),
                typeof(FlickDice),
                typeof(GoToJail),
                typeof(LevelUp),
                typeof(PerceptionCheck),
                typeof(PocketAce),
                typeof(Reroller),
                typeof(RollToMove),
                typeof(ThrowChips),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: CreativityId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AccumulativeStrike),
                typeof(BarrierBeacon),
                typeof(CraftyMove),
                typeof(Firewall),
                typeof(MakeshiftShield),
                typeof(MakeshiftSword),
                typeof(Mimicry),
                typeof(PaintBrush),
                typeof(Souvenirs),
                typeof(StrikingStrike),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: GoWithTheFlowId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Aqueducts),
                typeof(Cascade),
                typeof(Hail),
                typeof(HighTide),
                typeof(Hydraulics),
                typeof(IcyFloe),
                typeof(Pneumatics),
                typeof(ReleaseValve),
                typeof(Reservoir),
                typeof(StormFront),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: MarisaId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BlazingStar),
                typeof(CasketOfStars),
                typeof(EscapeVelocity),
                typeof(EventHorizon),
                typeof(GalacticHalo),
                typeof(GrandCross),
                typeof(LuminousStrike),
                typeof(MasterSpark),
                typeof(RisingStrike),
                typeof(UltimateShortwave),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: PrismaticId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(ChoiceCut),
                typeof(ExoticKnowledge),
                typeof(FlawlessPrism),
                typeof(GrabBag),
                typeof(ManyAsOne),
                typeof(PremiumSelection),
                typeof(PrismaticBarrier),
                typeof(QuirionDryad),
                typeof(ShimmeringStrike),
                typeof(SwordAndDagger),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ReplicatorsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(EnergyDrink),
                typeof(ExhaustiveWork),
                typeof(ExperimentalMerge),
                typeof(FrontloadedBash),
                typeof(IterativeDesign),
                typeof(MagicHand),
                typeof(Preparation),
                typeof(ReduceOverhead),
                typeof(SmallAdaptation),
                typeof(Xpansion),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: MadScienceId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Attach),
                typeof(Cheapen),
                typeof(Discombobulate),
                typeof(Enhance),
                typeof(Expand),
                typeof(Fortify),
                typeof(Improve),
                typeof(Piratify),
                typeof(Sharpen),
                typeof(Winterize),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: GemsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(CleanseGem),
                typeof(DiceGem),
                typeof(DrawGem),
                typeof(EnergyGem),
                typeof(FrostGem),
                typeof(LightningGem),
                typeof(OccultGem),
                typeof(PersistGem),
                typeof(RetainGem),
                typeof(TempStrengthGem),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: OrbId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Allocate),
                typeof(Augment),
                typeof(Charge),
                typeof(Emptiness),
                typeof(Fear),
                typeof(IcicleCrash),
                typeof(MaterialBoost),
                typeof(PmConsume),
                typeof(Stockpile),
                typeof(Thunderstruck),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: SummonsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Ambush),
                typeof(Elephant),
                typeof(FireSpirit),
                typeof(Leprechaun),
                typeof(Pandas),
                typeof(Porcupine),
                typeof(RainbowLouse),
                typeof(Specialist),
                typeof(SwarmOfBees),
                typeof(Wolves),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: DragonwrathId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Absolution),
                typeof(ChainsOfTruth),
                typeof(Condemn),
                typeof(HolyWrath),
                typeof(JudgementDay),
                typeof(PenanceShock),
                typeof(RazorWind),
                typeof(SacredTrial),
                typeof(SearingLight),
                typeof(WeightOfContrition),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: PsychicId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Brainwave),
                typeof(DeepDream),
                typeof(Gravity),
                typeof(MalleableFire),
                typeof(OneIsEnough),
                typeof(PhantomStep),
                typeof(PsychicCurse),
                typeof(Repel),
                typeof(RuleCancel),
                typeof(TelephonePole),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: RingOfPainId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Connection),
                typeof(Fright),
                typeof(Hollower),
                typeof(Hound),
                typeof(IceBeast),
                typeof(Loombird),
                typeof(Owl),
                typeof(RingSlime),
                typeof(Shackles),
                typeof(Vision),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: TransmutationId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AmalgamateWaters),
                typeof(CrystalLattice),
                typeof(CrystalResonance),
                typeof(DimensionalIcicles),
                typeof(Drench),
                typeof(FrozenCapsule),
                typeof(GhostlyMist),
                typeof(GlacialSynthesis),
                typeof(SearingSynthesis),
                typeof(ViscousShell),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: WeaponsId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(ArmorUp),
                typeof(CatONineTails),
                typeof(DeadlyArsenal),
                typeof(MegaUpgrade),
                typeof(PirateHook),
                typeof(PowderKeg),
                typeof(ReapersScythe),
                typeof(RearmingStrike),
                typeof(Salvager),
                typeof(Sword),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: WomanInBlueId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AttackVial),
                typeof(BlockVial),
                typeof(ChaosVial),
                typeof(DynamicVial),
                typeof(ExplosiveVial),
                typeof(FireVial),
                typeof(MetallicVial),
                typeof(QuickBrew),
                typeof(ToxicVial),
                typeof(VialOfMemory),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: DimensionGateId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(Anemia),
                typeof(BleedItOut),
                typeof(BoosterShot),
                typeof(LethalShot),
                typeof(RangersSetup),
                typeof(Scheme),
                typeof(Sustenance),
                typeof(TheEncyclopedia),
                typeof(TomeOfIntellect),
                typeof(Trace),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: AnomalyId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(FreeSpace),
                typeof(GoldenGun),
                typeof(MidnightOil),
                typeof(MindOverMatter),
                typeof(RitualSight),
                typeof(SealedSword),
                typeof(StrikeThroughFate),
                typeof(Thoughtweaving),
                typeof(VoraciousSigil),
                typeof(Wonder),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: ContentCreatorId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BaalorBash),
                typeof(Frostprime),
                typeof(HuttsGamble),
                typeof(OddOne),
                typeof(OlexasCloak),
                typeof(Retromation),
                typeof(Rhapsody),
                typeof(SneakyteakStrike),
                typeof(Tricky),
                typeof(Wanderbots),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: MonsterHunterId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(CarvingKnife),
                typeof(Greatsword),
                typeof(HunterRank),
                typeof(HuntingContract),
                typeof(HuntingInstincts),
                typeof(HuntingStrike),
                typeof(MhFocus),
                typeof(Paintball),
                typeof(PerfectDodge),
                typeof(TranqBomb),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: OdditiesId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(AutoBattler),
                typeof(Beacon),
                typeof(FinalForm),
                typeof(LetsDraft),
                typeof(LetsPlay8Ball),
                typeof(MidnightStrike),
                typeof(ShiningStyle),
                typeof(SleeveUp),
                typeof(StylePoints),
                typeof(ZaHando),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: PinnacleId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(ArrowStorm),
                typeof(BucketOfDregs),
                typeof(DroneSwarm),
                typeof(ElectromagneticBurst),
                typeof(MarvelousFeast),
                typeof(PinnacleReady),
                typeof(PocketTournament),
                typeof(StoneSword),
                typeof(TheSuckamid),
                typeof(TopOfTheSky),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: PixieId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BoosterPack),
                typeof(CosmicConverter),
                typeof(DimensionBreach),
                typeof(EnchantedRift),
                typeof(FastHands),
                typeof(Fetch),
                typeof(NeutronStar),
                typeof(Paintcan),
                typeof(PortalPunch),
                typeof(StarShower),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: RimworldId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(BurningPassion),
                typeof(Catharsis),
                typeof(ChainShotgun),
                typeof(EatWithoutTable),
                typeof(KillThirst),
                typeof(Luciferium),
                typeof(Pyromaniac),
                typeof(SpikeTrap),
                typeof(TaintedWeapon),
                typeof(TradeBeacon),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: RipId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(ArtAttack),
                typeof(DividedFury),
                typeof(FlimsyBash),
                typeof(FragileShrug),
                typeof(HazardousStrike),
                typeof(LeftBrain),
                typeof(RipInspiration),
                typeof(SurprisePack),
                typeof(TotalWeakness),
                typeof(ViciousCycle),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: IroncladId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmBarricade),
                typeof(PmBattleTrance),
                typeof(PmDoubleTap),
                typeof(PmHeadbutt),
                typeof(PmInflame),
                typeof(PmRampage),
                typeof(PmShrugItOff),
                typeof(PmThunderclap),
                typeof(PmUppercut),
                typeof(PmWhirlwind),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: SilentId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmBladeDance),
                typeof(PmBulletTime),
                typeof(PmCalculatedGamble),
                typeof(PmChoke),
                typeof(PmCloakAndDagger),
                typeof(PmFootwork),
                typeof(PmLegSweep),
                typeof(PmPrepared),
                typeof(PmSneakyStrike),
                typeof(PmStormOfSteel),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: DefectId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmBallLightning),
                typeof(PmBiasedCognition),
                typeof(PmCapacitor),
                typeof(PmCoolheaded),
                typeof(PmDefragment),
                typeof(PmDoomAndGloom),
                typeof(PmGlacier),
                typeof(PmHologram),
                typeof(PmMultiCast),
                typeof(PmRecursion),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: WatcherId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmCrushJoints),
                typeof(PmDeceiveReality),
                typeof(PmFasting),
                typeof(PmFollowUp),
                typeof(PmLessonLearned),
                typeof(PmPressurePoints),
                typeof(PmSandsOfTime),
                typeof(PmThirdEye),
                typeof(PmVault),
                typeof(PmWallop),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: AllForOneId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmAllForOne),
                typeof(PmBeamCell),
                typeof(PmEscapePlan),
                typeof(PmFinisher),
                typeof(PmFlex),
                typeof(PmFtl),
                typeof(PmGoForTheEyes),
                typeof(PmMachineLearning),
                typeof(PmScrape),
                typeof(PmStreamline),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: BulwarkId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmAfterImage),
                typeof(PmBackflip),
                typeof(PmConserveBattery),
                typeof(PmEquilibrium),
                typeof(PmJuggernaut),
                typeof(PmSanctity),
                typeof(PmSecondWind),
                typeof(PmSpiritShield),
                typeof(PmSteamBarrier),
                typeof(PmSwivel),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: PoisonId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(PmBouncingFlask),
                typeof(PmBurst),
                typeof(PmCatalyst),
                typeof(PmCorpseExplosion),
                typeof(PmCripplingCloud),
                typeof(PmDeadlyPoison),
                typeof(PmMalaise),
                typeof(PmNoxiousFumes),
                typeof(PmPoisonedStab),
                typeof(VenomDip),
            ]));

        PackRegistry.Register(new PackDefinition(
            Id: StatusId,
            AlwaysInclude: false,
            CardTypes:
            [
                typeof(DarkerEmbrace),
                typeof(PmEvolve),
                typeof(PmFireBreathing),
                typeof(PmImmolate),
                typeof(PmOverclock),
                typeof(PmPowerThrough),
                typeof(PmRecklessCharge),
                typeof(PmTrueGrit),
                typeof(PmTurbo),
                typeof(PmWildStrike),
            ]));
    }
}
