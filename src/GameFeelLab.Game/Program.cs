using GameFeelLab.Game;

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
