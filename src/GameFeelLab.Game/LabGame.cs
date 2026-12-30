using GameFeelLab.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace GameFeelLab.Game;

/// <summary>
/// The window: reads input, advances the stage in fixed ticks and draws it. The rules are all in
/// GameFeelLab.Core; nothing here decides what a technique does, except for the layered sound.
/// </summary>
public sealed class LabGame : Microsoft.Xna.Framework.Game
{
    private const int SlowFactor = 4;     // slow motion runs one tick every four frames
    private const int DemoHoldFrames = 60; // pause on the last image before the demo starts again
    private const int MatchDemoSeed = 5;

    private readonly GraphicsDeviceManager _graphics;
    private readonly Options _options;
    private readonly Controls _controls = new();
    private readonly Panel _panel = new();
    private readonly Tuning _tuning = new();

    private Canvas _canvas = null!;
    private Speakers? _speakers;
    private Stage _stage = null!;
    private Settings _settings;
    private TechniqueSet _techniques = TechniqueSet.None; // starts plain: turning things on is the point
    private Technique _focus = Technique.InputBuffering;
    private Technique? _demo;
    private bool _overview; // the match-3 demo with everything on, asked for with --demo Match
    private Room _room;
    private bool _split, _slow, _boxes, _hearsWith = true;
    private int _frame, _seed = 1, _hold;
    private StageInput _pending;
    private Cell _cursor = new(3, 3);
    private bool _showCursor;

    public LabGame(Options options)
    {
        _options = options;
        _settings = Settings.Load();
        if (options.Theme is not null) _settings = _settings with { Theme = options.Theme };
        if (options.Language is not null) _settings = _settings with { Language = options.Language };
        _boxes = options.Boxes;
        _room = options.Room;
        _demo = options.Demo;
        _graphics = new GraphicsDeviceManager(this) { GraphicsProfile = GraphicsProfile.HiDef };
        SetWindowSize();
        IsMouseVisible = true;
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
        Window.Title = "Game Feel Lab";
        Window.AllowUserResizing = true;
    }

    private bool InDemo => _demo is not null;
    private Palette Colors => Palette.For(_settings.ThemeOrSystem);
    private Look Look => new(Colors, _settings.LanguageOrSystem, _boxes);

    protected override void LoadContent()
    {
        _canvas = new Canvas(GraphicsDevice);
        if (_options.CaptureFolder is null) _speakers = new Speakers();
        if (_demo is { } technique) _focus = technique;
        if (_options.HasDemo && _demo is null) (_demo, _overview) = (_focus, true);
        BuildStage();
    }

    protected override void UnloadContent()
    {
        _speakers?.Dispose();
        _canvas.Dispose();
    }

    private void BuildStage()
    {
        _hold = 0;
        _pending = default;
        _stage = (InDemo, _room) switch
        {
            (true, Room.Match) when _overview => new MatchStage(MatchDemoSeed),
            (true, _) when _demo == Technique.LayeredSound => new LayeredSoundStage(CreateDemo),
            (true, _) when _demo == Technique.HitStop => new HitStopStage(CreateDemo),
            (true, _) => CreateDemo(),
            (_, Room.Action) => ActionStage.Create(_techniques, _split),
            _ => new MatchStage(_techniques, _split, _seed),
        };
    }

    private Stage CreateDemo() => _room == Room.Match
        ? new MatchStage(MatchDemos.Create(_demo!.Value))
        : new DemoStage(Demos.Create(_demo!.Value));

    protected override void Update(GameTime gameTime)
    {
        if (_options.CaptureFolder is { } folder)
        {
            Capture.Run(GraphicsDevice, _canvas, _stage, Look, _options, folder);
            Exit();
            return;
        }

        _controls.Read();
        if (!IsActive) { _speakers?.SetMusic(0f, 0f); return; } // paused while another window is in front
        if (_controls.Pressed(Keys.Escape)) { if (!InDemo) { Exit(); return; } Run(new Command(CommandKind.StopDemo)); }
        ReadCommands();
        if (!InDemo) Collect();
        Advance();
        base.Update(gameTime);
    }

    private void ReadCommands()
    {
        if (_controls.Held(Keys.LeftAlt, Keys.RightAlt) && _controls.Pressed(Keys.Enter)) { ToggleFullScreen(); return; }
        for (var i = 0; i < TechniqueSet.Count; i++)
            if (_controls.Pressed(Keys.F1 + i)) Run(new Command(CommandKind.Toggle, (Technique)i));

        (Keys Key, CommandKind Kind)[] keys =
        [
            (Keys.Enter, InDemo ? CommandKind.StopDemo : CommandKind.Demo), (Keys.Tab, CommandKind.Room), (Keys.V, CommandKind.Split),
            (Keys.G, CommandKind.Slow), (Keys.H, CommandKind.Boxes), (Keys.M, CommandKind.Mute), (Keys.B, CommandKind.Hear),
            (Keys.T, CommandKind.Theme), (Keys.L, CommandKind.Language), (Keys.N, CommandKind.AllOnOff), (Keys.R, CommandKind.Restart),
        ];
        foreach (var (key, kind) in keys)
            if (_controls.Pressed(key)) { Run(new Command(kind, _focus)); return; }

        if (_controls.Clicked) Run(_panel.CommandAt(_canvas.FromScreen(_controls.MousePosition)));
    }

    private void Run(Command command)
    {
        // A key of a technique that this room does not have does nothing.
        if (command.Kind is CommandKind.Toggle or CommandKind.Demo && !PanelState.Available(_room).Has(command.Technique)) return;
        switch (command.Kind)
        {
            case CommandKind.Toggle:
                _focus = command.Technique;
                Apply(_techniques.Toggle(command.Technique));
                break;
            case CommandKind.AllOnOff: ToggleAll(); break;
            case CommandKind.Demo: (_focus, _demo, _overview) = (command.Technique, command.Technique, false); BuildStage(); break;
            case CommandKind.StopDemo: _demo = null; BuildStage(); break;
            case CommandKind.Room: ChangeRoom(); break;
            case CommandKind.Split when !InDemo: _split = !_split; BuildStage(); break;
            case CommandKind.Restart: _seed++; BuildStage(); break;
            case CommandKind.Slow: _slow = !_slow; break;
            case CommandKind.Boxes: _boxes = !_boxes; break;
            case CommandKind.Mute when _speakers is not null: _speakers.ToggleMute(); break;
            case CommandKind.Hear when _stage.SideHeard is null: _hearsWith = !_hearsWith; break;
            case CommandKind.Theme:
                Save(_settings with { Theme = _settings.ThemeOrSystem == ThemeName.Dark ? ThemeName.Light : ThemeName.Dark });
                break;
            case CommandKind.Language:
                Save(_settings with { Language = _settings.LanguageOrSystem == Language.En ? Language.Pt : Language.En });
                break;
        }
    }

    /// <summary>Only touches what is on screen: what was chosen for the other room stays as it was.</summary>
    private void ToggleAll()
    {
        var available = PanelState.Available(_room);
        Apply(_techniques.HasAll(available) ? _techniques.Minus(available) : _techniques.Plus(available));
    }

    private void ChangeRoom()
    {
        _room = _room == Room.Action ? Room.Match : Room.Action;
        _overview = false;
        if (!PanelState.Available(_room).Has(_focus)) _focus = Technique.InputBuffering;
        if (InDemo) _demo = _focus;
        BuildStage();
    }

    private void Save(Settings settings)
    {
        _settings = settings;
        settings.Save();
    }

    /// <summary>Most techniques change in the middle of a jump. The ones that change the level start it again.</summary>
    private void Apply(TechniqueSet next)
    {
        var levelChanged = Enum.GetValues<Technique>()
            .Any(t => TechniqueSet.ChangesLevel(t) && _techniques.Has(t) != next.Has(t));
        _techniques = next;
        if (InDemo) { _demo = null; BuildStage(); return; }
        if (levelChanged && _room == Room.Action) BuildStage();
        else _stage.SetTechniques(next);
    }

    /// <summary>Adds up what was pressed, because in slow motion several frames go by between ticks.</summary>
    private void Collect()
    {
        var now = _controls.ForAction();
        var pick = _pending.Pick;
        if (_room == Room.Match)
        {
            var step = _controls.CursorStep();
            if (step != Point.Zero)
            {
                _showCursor = true;
                _cursor = new Cell(Math.Clamp(_cursor.X + step.X, 0, MatchBoard.Width - 1), Math.Clamp(_cursor.Y + step.Y, 0, MatchBoard.Height - 1));
            }
            if (_controls.PickPressed) pick = _cursor;
            if (_controls.Clicked && _stage.CellAt(_canvas.FromScreen(_controls.MousePosition)) is { } cell) (pick, _showCursor) = (cell, false);
        }
        _pending = new StageInput(
            now with { JumpPressed = now.JumpPressed || _pending.Action.JumpPressed, AttackPressed = now.AttackPressed || _pending.Action.AttackPressed },
            pick, false);
    }

    private void Advance()
    {
        if (_slow && ++_frame % SlowFactor != 0) return;
        if (_stage.Finished)
        {
            if (++_hold >= DemoHoldFrames) BuildStage();
            return;
        }
        _stage.Step(_pending, Colors);
        _pending = default;
        if (_speakers is not null) _stage.PlaySounds(_speakers, _stage.SideHeard ?? _hearsWith);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Colors.Surface);
        _canvas.Resize(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        _stage.Draw(_canvas, Panel.Stage, Look, _showCursor && !InDemo ? _cursor : null);
        _panel.Draw(_canvas, Look, new PanelState(_techniques, _room, _split, _slow, _boxes, _speakers?.Muted ?? true, _hearsWith,
            _stage.IsSplit && _stage.SideHeard is null, InDemo, _settings.ThemeOrSystem, _focus, _tuning), _canvas.FromScreen(_controls.MousePosition));
        base.Draw(gameTime);
    }

    /// <summary>A 16:9 window that takes three quarters of the screen height.</summary>
    private void SetWindowSize()
    {
        var height = Math.Clamp(GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Height * 3 / 4, 540, 1440);
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = (height * 16 / 9, height);
    }

    private void ToggleFullScreen()
    {
        _graphics.HardwareModeSwitch = false; // borderless, so changing windows is instant
        var full = !_graphics.IsFullScreen;
        var screen = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        if (full) (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = (screen.Width, screen.Height);
        else SetWindowSize();
        _graphics.IsFullScreen = full;
        _graphics.ApplyChanges();
    }
}
