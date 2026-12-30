using GameFeelLab.Game;

// SDL looks for controllers through DirectInput before the window appears, and one slow USB device can hold it for more
// than ten seconds (measured: 0.6 to 1.3 s without it, up to 19 s with it). Xbox, PlayStation and Switch controllers use
// other paths. Whoever has an old generic pad can bring it back with SDL_DIRECTINPUT_ENABLED=1.
const string DirectInput = "SDL_DIRECTINPUT_ENABLED";
if (Environment.GetEnvironmentVariable(DirectInput) is null) Environment.SetEnvironmentVariable(DirectInput, "0");

try
{
    using var game = new LabGame(Options.Parse(args));
    game.Run();
    return 0;
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
