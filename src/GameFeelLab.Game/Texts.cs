using GameFeelLab.Core;

namespace GameFeelLab.Game;

/// <summary>Everything written on screen, in both languages. Technique names stay in English on purpose.</summary>
public static class Texts
{
    private static readonly Dictionary<string, (string En, string Pt)> Table = new()
    {
        ["room.Action"] = ("Room: action", "Sala: ação"),
        ["room.Match"] = ("Room: match-3", "Sala: match-3"),
        ["split"] = ("Split screen", "Tela dividida"),
        ["speed.normal"] = ("Normal speed", "Velocidade normal"),
        ["freeze.on"] = ("Frozen for {0}", "Congelou {0}"),
        ["freeze.off"] = ("No freeze", "Não congelou"),
        ["slow"] = ("Slow motion", "Câmera lenta"),
        ["boxes"] = ("Show boxes", "Ver colisões"),
        ["sound.on"] = ("Sound: on", "Som: ligado"),
        ["sound.off"] = ("Sound: off", "Som: mudo"),
        ["hear.off"] = ("Hearing: without", "Ouvindo: sem"),
        ["hear.on"] = ("Hearing: with", "Ouvindo: com"),
        ["theme.Dark"] = ("Theme: dark", "Tema: escuro"),
        ["theme.Light"] = ("Theme: light", "Tema: claro"),
        ["language"] = ("Language: English", "Idioma: português"),
        ["all.on"] = ("Turn all on", "Ligar todas"),
        ["all.off"] = ("Turn all off", "Desligar todas"),
        ["demo.stop"] = ("Stop demo", "Parar demo"),
        ["demo"] = ("Demo", "Demo"),
        ["without"] = ("WITHOUT", "SEM"),
        ["with"] = ("WITH", "COM"),
        ["same.input"] = ("Same presses on both sides", "Mesmos comandos nos dois lados"),
        ["same.situation"] = ("Same situation on both sides", "Mesma situação nos dois lados"),
        ["group.0"] = ("1. The game understands you", "1. O jogo entende você"),
        ["group.1"] = ("2. Every action has weight", "2. Cada ação tem peso"),
        ["group.2"] = ("3. Losing without anger", "3. Perder sem raiva"),
        ["group.3"] = ("4. Wanting one more go", "4. Vontade de continuar"),
        ["controls.Action"] = ("Arrows or A/D: run    Space: jump    J or X: hit    R: restart",
            "Setas ou A/D: correr    Espaço: pular    J ou X: bater    R: recomeçar"),
        ["controls.Match"] = ("Click two neighbours to swap them, or use arrows and Space    R: restart",
            "Clique em duas peças vizinhas para trocar, ou use setas e Espaço    R: recomeçar"),
        ["lost"] = ("You lost", "Você perdeu"),
        ["done"] = ("You did {0}% of the way", "Você fez {0}% do caminho"),
        ["best"] = ("Best before this: {0}%", "Melhor até então: {0}%"),
        ["left"] = ("Only {0} left to collect", "Faltaram só {0}"),
        ["left.many"] = ("{0} left to collect", "Faltaram {0}"),
        ["again"] = ("Press jump to try again", "Aperte pular para tentar de novo"),
        ["again.match"] = ("Click to try again", "Clique para tentar de novo"),
        ["loading"] = ("Loading...", "Carregando..."),
        ["won"] = ("You made it!", "Você conseguiu!"),
        ["attempt"] = ("Try {0}", "Tentativa {0}"),
        ["score"] = ("Score", "Pontos"),
        ["moves"] = ("Moves", "Jogadas"),
        ["goal"] = ("Collect", "Colete"),
        ["queued"] = ("Next move saved", "Próxima jogada guardada"),
        ["sign.teach"] = ("Teach", "Ensina"),
        ["sign.test"] = ("Test", "Testa"),
        ["sign.twist"] = ("Twist", "Muda"),
        ["sign.risk"] = ("Triple coins up here", "Moedas em triplo aqui em cima"),
        ["sign.peak"] = ("Tension", "Tensão"),
        ["sign.rest"] = ("Release", "Alívio"),
        ["match.title"] = ("The same ideas in a match-3", "As mesmas ideias em um match-3"),
        ["key.jump"] = ("Jump", "Pular"),
        ["press.waiting"] = ("Saved...", "Guardado..."),
        ["press.lost"] = ("Not on the floor: ignored", "Fora do chão: ignorado"),
        ["press.early.saved"] = ("{0} early: saved", "{0} antes: guardado"),
        ["press.early.lost"] = ("{0} early: ignored", "{0} antes: ignorado"),
        ["press.late.saved"] = ("{0} late: accepted", "{0} depois: aceito"),
        ["press.late.lost"] = ("{0} late: ignored", "{0} depois: ignorado"),
        ["layer.click"] = ("Click", "Estalo"),
        ["layer.thump"] = ("Thump", "Grave"),
        ["layer.debris"] = ("Debris", "Destroços"),
        ["audition"] = ("One layer at a time, then all together", "Uma camada por vez, depois todas juntas"),
        ["listening"] = ("Listening:", "Ouvindo:"),
        ["match.ignored"] = ("Move ignored: pieces are still moving", "Jogada ignorada: as peças ainda se movem"),
        ["match.freeze"] = ("Freeze: {0}", "Congelou: {0}"),
        ["match.low"] = ("Only {0} moves left!", "Só mais {0} jogadas!"),
        ["match.last"] = ("Last move!", "Última jogada!"),
        ["match.wait"] = ("Waiting: {0:0.0} s", "Esperando: {0:0.0} s"),
        ["match.back"] = ("Playing again in {0:0.0} s", "De volta em {0:0.0} s"),

        ["InputBuffering"] = ("Remembers a press made a little too early and runs it as soon as it can.",
            "Guarda o comando dado um pouco antes da hora e executa assim que dá."),
        ["CoyoteTime"] = ("Still accepts the jump just after you run off the ledge.",
            "Ainda aceita o pulo logo depois que você sai da borda."),
        ["ForgivingHurtbox"] = ("The area that gets hurt is smaller than the drawing, so a graze is a dodge.",
            "A área que sofre dano é menor que o desenho, então passar raspando vale como desvio."),
        ["HitStop"] = ("Freezes the game for an instant on contact, so the hit can be felt.",
            "Congela o jogo por um instante no contato, e o golpe ganha peso."),
        ["LayeredSound"] = ("Builds the hit in layers: a click, a low thump and, on the big ones, debris.",
            "Monta o golpe em camadas: um estalo, um grave e, nos mais fortes, destroços."),
        ["ComboMeter"] = ("Rewards hits in a row, with a timer. Repeating one move does not count.",
            "Premia golpes em sequência, com tempo. Repetir o mesmo golpe não conta."),
        ["Telegraph"] = ("Shows the attack before it lands: pose, sound and the area in danger.",
            "Mostra o ataque antes de ele sair: pose, som e a área de perigo."),
        ["SoClose"] = ("Shows how far you really got. Never a fake near miss.",
            "Mostra até onde você chegou de verdade. Nunca um quase falso."),
        ["InstantRetry"] = ("One press and you are back at the last checkpoint.",
            "Um toque e você já está de volta ao último ponto salvo."),
        ["RiskReward"] = ("A safe path that pays little and a dangerous one that pays triple.",
            "Um caminho seguro que paga pouco e um perigoso que paga o triplo."),
        // The same ideas, as they work in the match-3.
        ["Match.InputBuffering"] = ("Saves the move you make while pieces are falling and plays it when they settle.",
            "Guarda a jogada feita enquanto as peças caem e executa quando elas param."),
        ["Match.ComboMeter"] = ("Each wave of a chain reaction multiplies the points of the next one.",
            "Cada onda de uma reação em cadeia multiplica os pontos da próxima."),
        ["Match.Telegraph"] = ("Warns when three moves are left, while there is still time to change plans.",
            "Avisa quando faltam três jogadas, enquanto ainda dá para mudar de plano."),
        ["Match.SoClose"] = ("Shows how many pieces were really missing. Never a fake near miss.",
            "Mostra quantas peças faltaram de verdade. Nunca um quase falso."),
        ["Match.InstantRetry"] = ("One click and the same board is back.", "Um clique e o mesmo tabuleiro está de volta."),
        ["TeachTestTwist"] = ("Teaches a jump safely, tests it for real, then adds something new.",
            "Ensina o pulo sem risco, testa pra valer e depois muda alguma coisa."),
        ["TensionRelease"] = ("Fights come in growing waves with a rest between them.",
            "As lutas vêm em ondas cada vez maiores, com descanso entre elas."),
    };

    private static readonly Dictionary<Technique, string> Names = new()
    {
        [Technique.InputBuffering] = "Input Buffering", [Technique.CoyoteTime] = "Coyote Time",
        [Technique.ForgivingHurtbox] = "Forgiving Hurtbox", [Technique.HitStop] = "Hit Stop",
        [Technique.LayeredSound] = "Layered Impact Sound", [Technique.ComboMeter] = "Combo Meter",
        [Technique.Telegraph] = "Telegraphed Danger", [Technique.SoClose] = "So Close",
        [Technique.InstantRetry] = "Instant Retry", [Technique.RiskReward] = "Risk and Reward",
        [Technique.TeachTestTwist] = "Teach, Test, Twist", [Technique.TensionRelease] = "Tension and Release",
    };

    public static string Get(string key, Language language)
    {
        var (en, pt) = Table[key];
        return language == Language.Pt ? pt : en;
    }

    public static string Name(Technique technique) => Names[technique];

    public static string Explain(Technique technique, Room room, Language language)
    {
        var special = $"Match.{technique}";
        return Get(room == Room.Match && Table.ContainsKey(special) ? special : technique.ToString(), language);
    }

    public static string Milliseconds(int ticks) => $"{(ticks * 1000 + 30) / 60} ms";

    /// <summary>The value in use, so the screen always tells the truth about the tuning.</summary>
    public static string Value(Technique technique, Room room, Tuning t)
    {
        // Only these two use the same numbers in both rooms.
        if (room == Room.Match && technique is not (Technique.HitStop or Technique.InstantRetry)) return "";

        static string Ms(int ticks) => Milliseconds(ticks);
        return technique switch
        {
            Technique.InputBuffering => Ms(t.BufferTicks),
            Technique.CoyoteTime => Ms(t.CoyoteTicks),
            Technique.ForgivingHurtbox => $"-{t.HurtboxSideInset:0} px",
            Technique.HitStop => $"{Ms(t.HitStopTicks)} / {Ms(t.HeavyHitStopTicks)}",
            Technique.ComboMeter => $"{t.ComboTicks / 60f:0.#} s, max x{t.MaxMultiplier}",
            Technique.Telegraph => Ms(t.WindupTicks),
            Technique.InstantRetry => Ms(t.InstantRetryDelayTicks),
            _ => "",
        };
    }
}
