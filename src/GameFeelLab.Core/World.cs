using System.Numerics;

namespace GameFeelLab.Core;

public enum WorldState { Playing, Dead, Won }

/// <summary>What the defeat screen is doing. Ready means the next press restarts.</summary>
public enum DefeatPhase { None, Falling, Ready, Loading }

/// <summary>What became of a press of the jump button.</summary>
public enum JumpOutcome
{
    /// <summary>Remembered and not answered yet: still in the air, or held by the freeze of a hit.</summary>
    Waiting,

    /// <summary>On the floor, at the right time.</summary>
    Jumped,

    /// <summary>Pressed too early and used on landing, by Input Buffering.</summary>
    Saved,

    /// <summary>Pressed after leaving the ledge and accepted, by Coyote Time.</summary>
    Late,

    Missed,
}

/// <param name="Position">Where the feet were when the button went down.</param>
/// <param name="Offset">Ticks away from the right moment: negative is early, positive is late, 0 is on time or unknown.</param>
public readonly record struct JumpPress(Vector2 Position, int Tick, JumpOutcome Outcome, int Offset = 0);

/// <summary>
/// One complete game. It advances in fixed ticks and depends only on its level, techniques and inputs, so
/// two worlds fed the same input can be compared side by side and the result is always the same.
/// This file holds the main loop, combo and defeat; see World.Player.cs and World.Combat.cs for the rest.
/// </summary>
public sealed partial class World
{
    public const float TickSeconds = 1f / 60f;

    /// <summary>Fall this far below the floor and the attempt is over.</summary>
    private const float KillDepth = 160f;

    private readonly List<SimEvent> _events = [];
    private readonly bool[] _coinTaken;

    // What was already earned at the last checkpoint, so a retry neither pays twice nor takes anything away.
    private readonly bool[] _savedCoins;
    private readonly bool[] _savedKills;
    private InputFrame _latched;
    private int _checkpointScore;
    private float _respawnX;
    private int _sameMoveCount;
    private AttackMove _lastMove;
    private bool _retryRequested;

    public World(Level level, TechniqueSet techniques, Tuning? tuning = null)
    {
        Level = level;
        Techniques = techniques;
        Tuning = tuning ?? new Tuning();
        _coinTaken = new bool[level.Coins.Count];
        _savedCoins = new bool[level.Coins.Count];
        _savedKills = new bool[level.Enemies.Count];
        _respawnX = level.StartX;
        Enemies = [.. level.Enemies.Select(spawn => new Enemy(spawn))];
        Player = new Player { Position = new Vector2(level.StartX, 0f), Grounded = true, Health = Tuning.MaxHealth };
    }

    public Level Level { get; }
    public TechniqueSet Techniques { get; private set; }
    public Tuning Tuning { get; }
    public Player Player { get; private set; }
    public Enemy[] Enemies { get; }
    public IReadOnlyList<SimEvent> Events => _events;

    public WorldState State { get; private set; }
    public int Tick { get; private set; }

    /// <summary>Like <see cref="Tick"/>, but it stops during hit stop. Moving blades follow this one.</summary>
    public int Clock { get; private set; }
    public int StateTick { get; private set; }
    public int FreezeLeft { get; private set; }
    public int Score { get; private set; }
    public int CoinCount { get; private set; }
    public int Attempts { get; private set; } = 1;
    public int Multiplier { get; private set; } = 1;
    public int ComboLeft { get; private set; }

    /// <summary>How much of the level was done when the last attempt ended, from 0 to 1. Always the real value.</summary>
    public float LastProgress { get; private set; }

    /// <summary>Best progress before the last attempt, so the defeat screen can show the line to beat.</summary>
    public float PreviousBest { get; private set; }

    public float Progress => Math.Clamp((Player.Position.X - Level.StartX) / (Level.GoalX - Level.StartX), 0f, 1f);

    public DefeatPhase Defeat { get; private set; }

    /// <summary>The last press of the jump button and its result. It only informs: no rule reads it.</summary>
    public JumpPress? LastJump { get; private set; }

    /// <summary>True while the jump button is down, on the tick just run.</summary>
    public bool JumpHeld { get; private set; }

    public bool Has(Technique technique) => Techniques.Has(technique);

    public bool IsCoinTaken(int index) => _coinTaken[index];

    /// <summary>
    /// How intense the moment is, from 0 to 1. It drives the drums. Without Tension and Release the music
    /// stays at one level, like the fights do.
    /// </summary>
    public float Tension
    {
        get
        {
            if (!Has(Technique.TensionRelease)) return 0.6f;
            var near = Enemies.Count(e => e.Alive && Math.Abs(e.Position.X - Player.Position.X) < 230f);
            return Math.Min(1f, near * 0.4f);
        }
    }

    /// <summary>Changes the active techniques in place. Level techniques need a new world instead.</summary>
    public void SetTechniques(TechniqueSet techniques)
    {
        Techniques = techniques;
        if (!Has(Technique.ComboMeter)) EndCombo();
    }

    public void Step(InputFrame input)
    {
        _events.Clear();
        Tick++;
        if (FreezeLeft == 0) Clock++;
        JumpHeld = input.JumpHeld;

        if (State == WorldState.Dead) { StepDefeat(input); return; }
        if (State == WorldState.Won) { StepWon(input); return; }

        // Taken from the button itself, so a press during a freeze is shown when the finger moved.
        if (input.JumpPressed) LastJump = new JumpPress(Player.Position, Tick, JumpOutcome.Waiting);

        // During hit stop nothing moves, but a press is never thrown away: it runs when the freeze ends.
        if (FreezeLeft > 0)
        {
            FreezeLeft--;
            _latched = new InputFrame(0f, false, _latched.JumpPressed || input.JumpPressed,
                _latched.AttackPressed || input.AttackPressed);
            return;
        }

        input = input with
        {
            JumpPressed = input.JumpPressed || _latched.JumpPressed,
            AttackPressed = input.AttackPressed || _latched.AttackPressed,
        };
        _latched = default;

        StepPlayer(input);
        StepSwing();
        StepEnemies();
        StepHazards();
        if (State != WorldState.Playing) return;
        StepPickups();
        StepCombo();
    }

    private void Emit(SimEventKind kind, Vector2 position, int value = 0) => _events.Add(new SimEvent(kind, position, value));

    private void StepPickups()
    {
        var body = Player.Body;
        for (var i = 0; i < _coinTaken.Length; i++)
        {
            if (_coinTaken[i] || !body.OverlapsCircle(Level.Coins[i], 9f)) continue;
            _coinTaken[i] = true;
            CoinCount++;
            Score += 10 * Multiplier;
            Emit(SimEventKind.Coin, Level.Coins[i]);
        }

        foreach (var checkpoint in Level.Checkpoints)
        {
            if (Player.Position.X < checkpoint || checkpoint <= _respawnX) continue;
            _respawnX = checkpoint;
            SaveProgress();
            // Without Instant Retry the level restarts from the beginning, so there is nothing to announce.
            if (Has(Technique.InstantRetry)) Emit(SimEventKind.Checkpoint, new Vector2(checkpoint, 0f));
        }

        if (Player.Position.X < Level.GoalX) return;
        State = WorldState.Won;
        StateTick = 0;
        FreezeLeft = 0;
        if (LastJump is { Outcome: JumpOutcome.Waiting }) SettleJump(JumpOutcome.Missed); // that jump will never happen
        Emit(SimEventKind.Win, Player.Position);
    }

    private void SaveProgress()
    {
        _checkpointScore = Score;
        _coinTaken.CopyTo(_savedCoins, 0);
        for (var i = 0; i < Enemies.Length; i++) _savedKills[i] = !Enemies[i].Alive;
    }

    /// <summary>Forgets every checkpoint, for a run that starts from the beginning.</summary>
    private void RestartLevel()
    {
        _checkpointScore = 0;
        Array.Clear(_savedCoins);
        Array.Clear(_savedKills);
        Respawn(Level.StartX);
    }

    /// <summary>A hit raises the multiplier and refills the timer, unless the same move is being repeated.</summary>
    private void RegisterComboHit(AttackMove move)
    {
        if (!Has(Technique.ComboMeter)) return;
        _sameMoveCount = move == _lastMove ? _sameMoveCount + 1 : 1;
        _lastMove = move;
        if (_sameMoveCount > Tuning.SameMoveLimit) return;
        Multiplier = Math.Min(Tuning.MaxMultiplier, Multiplier + 1);
        ComboLeft = Tuning.ComboTicks;
        Emit(SimEventKind.ComboUp, Player.Position, Multiplier);
    }

    private void StepCombo()
    {
        if (ComboLeft <= 0 || --ComboLeft > 0) return;
        EndCombo();
        Emit(SimEventKind.ComboLost, Player.Position);
    }

    private void EndCombo()
    {
        Multiplier = 1;
        ComboLeft = 0;
        _sameMoveCount = 0;
        _lastMove = AttackMove.None;
    }

    private void Die()
    {
        PreviousBest = Math.Max(PreviousBest, LastProgress);
        LastProgress = Progress;
        State = WorldState.Dead;
        StateTick = 0;
        Defeat = DefeatPhase.Falling;
        _retryRequested = false;
        FreezeLeft = 0;
        if (LastJump is { Outcome: JumpOutcome.Waiting }) SettleJump(JumpOutcome.Missed);
        EndCombo();
        Emit(SimEventKind.Death, Player.Position);
    }

    private void StepDefeat(InputFrame input)
    {
        StateTick++;
        var instant = Has(Technique.InstantRetry);

        switch (Defeat)
        {
            case DefeatPhase.Falling:
                // A press during the short instant delay counts. The classic animation ignores presses.
                _retryRequested |= instant && input.AnyPressed;
                if (StateTick >= (instant ? Tuning.InstantRetryDelayTicks : Tuning.ClassicDeathTicks)) Defeat = DefeatPhase.Ready;
                break;
            case DefeatPhase.Ready when input.AnyPressed || _retryRequested:
                if (instant) { Respawn(_respawnX); break; }
                Defeat = DefeatPhase.Loading;
                StateTick = 0;
                break;
            case DefeatPhase.Loading when StateTick >= Tuning.ClassicLoadTicks:
                RestartLevel();
                break;
        }
    }

    private void StepWon(InputFrame input)
    {
        StateTick++;
        if (StateTick < 45 || !input.AnyPressed) return;
        RestartLevel();
    }

    /// <summary>Puts everything back as it was at the last checkpoint, in memory, with no loading.</summary>
    private void Respawn(float x)
    {
        _respawnX = x;
        for (var i = 0; i < Enemies.Length; i++)
            Enemies[i] = new Enemy(Level.Enemies[i]) { State = _savedKills[i] ? EnemyState.Dead : EnemyState.Idle };

        _savedCoins.CopyTo(_coinTaken, 0);
        CoinCount = _savedCoins.Count(taken => taken);

        Score = _checkpointScore;
        // A moment of safety, in case an enemy waits near the checkpoint.
        Player = new Player
        {
            Position = new Vector2(x, 0f), Grounded = true, Health = Tuning.MaxHealth, Invulnerable = Tuning.InvulnerableTicks,
        };
        EndCombo();
        _latched = default;
        LastJump = null;
        FreezeLeft = 0;
        State = WorldState.Playing;
        Defeat = DefeatPhase.None;
        Attempts++;
        Emit(SimEventKind.Respawn, Player.Position);
    }
}
