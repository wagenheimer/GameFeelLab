namespace GameFeelLab.Core;

/// <summary>The twelve techniques that can be switched on and off while the game runs.</summary>
public enum Technique
{
    InputBuffering,
    CoyoteTime,
    ForgivingHurtbox,
    HitStop,
    LayeredSound,
    ComboMeter,
    Telegraph,
    SoClose,
    InstantRetry,
    RiskReward,
    TeachTestTwist,
    TensionRelease,
}

/// <summary>Immutable set of active techniques. Each world owns one, so two worlds can differ side by side.</summary>
public readonly record struct TechniqueSet(int Bits)
{
    public static readonly int Count = Enum.GetValues<Technique>().Length;
    public static readonly TechniqueSet None = new(0);
    public static readonly TechniqueSet All = new((1 << Count) - 1);

    public static TechniqueSet Only(Technique technique) => new(1 << (int)technique);

    public bool Has(Technique technique) => (Bits & (1 << (int)technique)) != 0;

    public TechniqueSet Toggle(Technique technique) => new(Bits ^ (1 << (int)technique));

    /// <summary>True when every technique of the other set is on here too.</summary>
    public bool HasAll(TechniqueSet others) => (Bits & others.Bits) == others.Bits;

    public TechniqueSet Plus(TechniqueSet others) => new(Bits | others.Bits);

    public TechniqueSet Minus(TechniqueSet others) => new(Bits & ~others.Bits);

    /// <summary>These three change the level itself, so switching them needs a new level.</summary>
    public static bool ChangesLevel(Technique technique) =>
        technique is Technique.RiskReward or Technique.TeachTestTwist or Technique.TensionRelease;
}
