using GameFeelLab.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace GameFeelLab.Game;

/// <summary>Reads keyboard, mouse and gamepad once per frame.</summary>
public sealed class Controls
{
    private const float StickDeadZone = 0.3f;

    private KeyboardState _keys, _oldKeys;
    private MouseState _mouse, _oldMouse;
    private GamePadState _pad, _oldPad;

    public void Read()
    {
        (_oldKeys, _oldMouse, _oldPad) = (_keys, _mouse, _pad);
        (_keys, _mouse, _pad) = (Keyboard.GetState(), Mouse.GetState(), GamePad.GetState(PlayerIndex.One));
    }

    public Point MousePosition => _mouse.Position;
    public bool Clicked => _mouse.LeftButton == ButtonState.Pressed && _oldMouse.LeftButton == ButtonState.Released;

    public bool Pressed(Keys key) => _keys.IsKeyDown(key) && _oldKeys.IsKeyUp(key);
    public bool Held(params Keys[] keys) => keys.Any(_keys.IsKeyDown);

    private bool PadPressed(Buttons button) => _pad.IsButtonDown(button) && _oldPad.IsButtonUp(button);

    public InputFrame ForAction()
    {
        var move = (Held(Keys.Right, Keys.D) ? 1f : 0f) - (Held(Keys.Left, Keys.A) ? 1f : 0f);
        if (move == 0f && Math.Abs(_pad.ThumbSticks.Left.X) > StickDeadZone) move = _pad.ThumbSticks.Left.X;
        if (_pad.IsButtonDown(Buttons.DPadRight)) move = 1f;
        if (_pad.IsButtonDown(Buttons.DPadLeft)) move = -1f;
        return new InputFrame(move,
            Held(Keys.Space, Keys.Up, Keys.W) || _pad.IsButtonDown(Buttons.A),
            Pressed(Keys.Space) || Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.A),
            Pressed(Keys.J) || Pressed(Keys.X) || PadPressed(Buttons.X));
    }

    /// <summary>One cell in a direction for the match-3 cursor, or nothing.</summary>
    public Point CursorStep()
    {
        int Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
        return new Point(
            Axis(Pressed(Keys.Right) || PadPressed(Buttons.DPadRight), Pressed(Keys.Left) || PadPressed(Buttons.DPadLeft)),
            Axis(Pressed(Keys.Down) || PadPressed(Buttons.DPadDown), Pressed(Keys.Up) || PadPressed(Buttons.DPadUp)));
    }

    public bool PickPressed => Pressed(Keys.Space) || PadPressed(Buttons.A);
}
