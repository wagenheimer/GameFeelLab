using GameFeelLab.Game;

// SDL looks for controllers through DirectInput before the window appears. Without that search the window usually opens in
// about 0.8 s instead of 1.6 s. It does not explain every slow opening: some of ten seconds were seen even without it.
// Xbox, PlayStation and Switch controllers use other paths. Whoever has an old generic pad can bring the search back with
// SDL_DIRECTINPUT_ENABLED=1.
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
