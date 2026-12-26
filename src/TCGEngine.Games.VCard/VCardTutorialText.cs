// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// The words the tutorial shows, in the languages this build ships.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the text lives in the module and not only in the client's catalogues.</b> The client keeps its
/// UI strings in <c>ui.*.json</c> and the module may not reference the client. But an id that resolves
/// nowhere is a tutorial a player cannot read, and nothing in the client's catalogue can be tested from
/// here. So the module owns the text it needs, keyed by the same ids the script uses, and a test asserts
/// that every id in <see cref="VCardTutorial.TextIds"/> resolves in every shipped language. The client can
/// copy these into its own catalogues later; what it cannot do is ship a step with no words.
/// </para>
/// <para>
/// <b>The five languages the client ships.</b> English is the base; German, Spanish, Japanese and Simplified
/// Chinese follow the client's catalogues (en, de, es, ja, zh_CN), so a player never meets a lesson in a
/// language the rest of the screen is not in. Card names stay as printed - the publisher's wording - and so do
/// rule paragraph numbers.
/// </para>
/// <para>
/// <b>The rule paragraph is a footnote, not part of the sentence.</b> Each step carries its paragraph
/// (<see cref="VCardTutorialStep.Rule"/>) and the client prints it as a small "Rule 7.3.0.2" line under the text; the
/// sentences themselves stay short (three at most) and free of paragraph numbers. A test enforces both.
/// </para>
/// </remarks>
public static class VCardTutorialText
{
    /// <summary>The languages this build carries tutorial text for.</summary>
    public static IReadOnlyList<string> Locales { get; } = ["en", "de", "es", "ja", "zh_CN"];

    /// <summary>
    /// The catalogues by locale.
    /// </summary>
    /// <remarks>
    /// <b>A property, not a static field, and that is a defect fix.</b> As a field it was initialised
    /// before <c>English</c> and <c>German</c>, which are declared below it - static fields initialise in
    /// declaration order, so the dictionary was built from two nulls and every lookup threw. The tests
    /// caught it; a player would have seen an empty tutorial panel.
    /// </remarks>
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalogues =>
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = English,
            ["de"] = German,
            ["es"] = Spanish,
            ["ja"] = Japanese,
            ["zh_CN"] = SimplifiedChinese,
        };

    private static readonly IReadOnlyDictionary<string, string> English =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "How you win",

            ["vcard.tutorial.goal.body"] =
                "Win a combat and you score a point. Three points win a normal match; this short lesson needs only one. Both scores are on the side panels.",

            ["vcard.tutorial.hand.title"] =
                "Your hand",

            ["vcard.tutorial.hand.body"] =
                "You start with seven cards and draw one more every turn. Only you can see them. Soon you will click a card here to play it.",

            ["vcard.tutorial.boardSetup.title"] =
                "Board Setup",

            ["vcard.tutorial.boardSetup.body"] =
                "Before turn one, each player put one Power Level 8 VTuber face down on the Active Spot, the lit place in front. Yours was turned face up when your turn began; your opponent's stays hidden until their first turn. Only the Active VTuber fights.",

            ["vcard.tutorial.powerLevel.title"] =
                "Power Level",

            ["vcard.tutorial.powerLevel.body"] =
                "The number in the round disc on a card is its Power Level (PL). In combat the higher PL of the two Active VTubers wins. It starts at the printed value and changes with what is around the card.",

            ["vcard.tutorial.playMascot.title"] =
                "Add a Mascot",

            ["vcard.tutorial.playMascot.body"] =
                "Play Pestonini: tap it in your hand, then press the round, glowing play symbol above the card. A Mascot goes to the Mascot Spot beside your Active VTuber. It never fights; it supports the VTuber.",

            ["vcard.tutorial.elementBonus.title"] =
                "Same element: +1",

            ["vcard.tutorial.elementBonus.body"] =
                "Pestonini and Monarch are both Water. A Mascot of the same element gives the Active VTuber +1 PL. Its disc turns green and shows the +1.",

            ["vcard.tutorial.playBackstage.title"] =
                "Backstage",

            ["vcard.tutorial.playBackstage.body"] =
                "Play your second Monarch. It goes to a Backstage Spot behind your Active VTuber; there are four. Backstage VTubers do not fight, but they decide a tied combat and one steps up after combat.",

            ["vcard.tutorial.evolve.title"] =
                "Evolve",

            ["vcard.tutorial.evolve.body"] =
                "Play the Power Level 9 Monarch onto your Active Monarch. Evolving puts the higher form in place of the lower one, on the same spot. Going from 8 to 9 also draws you a card.",

            ["vcard.tutorial.supports.title"] =
                "Supports",

            ["vcard.tutorial.supports.body"] =
                "Supports are the cards that are no VTuber, Mascot or World; you may play two in each Main Phase. A Boost works once and is discarded, an Ally attaches to a VTuber, a Reinforcement answers your opponent's move. Lesson 2 plays all three.",

            ["vcard.tutorial.worldSpot.title"] =
                "The shared World",

            ["vcard.tutorial.worldSpot.body"] =
                "Play Shimmering Depths. A World goes to the World Spot, which belongs to both players; a new World replaces the old one. Its text works after combat, but this short lesson ends first.",

            ["vcard.tutorial.endTurn.title"] =
                "End your turn",

            ["vcard.tutorial.endTurn.body"] =
                "You play cards only in your Main Phase. When you are done, press “End Main Phase”; the other phases pass by themselves. Then your opponent takes a turn.",

            ["vcard.tutorial.combat.title"] =
                "Combat after six turns each",

            ["vcard.tutorial.combat.body"] =
                "Keep ending your turns. When both of you have taken six, combat happens: the Active VTubers compare Power Level and the higher one wins. Your side panel counts the turns you have left.",

            ["vcard.tutorial.point.title"] =
                "You won the combat",

            ["vcard.tutorial.point.body"] =
                "Your Power Level was higher, so you score one point. In this short format, that wins the match.",

            ["vcard.tutorial.done.title"] =
                "That was a whole game",

            ["vcard.tutorial.done.body"] =
                "Points, spots, Power Level, evolving and combat: that is the game. In a normal match both Active VTubers are discarded after combat, a Backstage VTuber steps up, and you play on to three points. Lesson 2 shows effects and tricks.",

            ["vcard.tutorial.fx.intro.title"] =
                "Effects and tricks",

            ["vcard.tutorial.fx.intro.body"] =
                "Most cards carry an effect, and a label names its type: Snap works when you play the card, Lock when you lock it, Passive while its condition holds. Now you use them against a Grass opponent.",

            ["vcard.tutorial.fx.lock.title"] =
                "Lock Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Click Ikumi and press the round Lock button; the card turns sideways and its Lock effect works once. It flips a coin (a Crit): on heads the table asks who gets +1 PL, so choose Ikumi.",

            ["vcard.tutorial.fx.crit.title"] =
                "Crit: a coin flip",

            ["vcard.tutorial.fx.crit.body"] =
                "A Crit is a coin flip: heads is a success and the effect pays off, tails is a fail and nothing happens. The log shows how your coin landed.",

            ["vcard.tutorial.fx.backstage.title"] =
                "Backstage",

            ["vcard.tutorial.fx.backstage.body"] =
                "Play Hunter's Moon Juniper onto the Backstage. A Backstage VTuber does not fight, but it can Lock too, and it steps up after combat.",

            ["vcard.tutorial.fx.boost.title"] =
                "A Boost",

            ["vcard.tutorial.fx.boost.body"] =
                "Play Double Down. A Boost works the moment it is played and then goes to the discard pile. This one gives +1 PL to two of your VTubers.",

            ["vcard.tutorial.fx.ally.title"] =
                "An Ally",

            ["vcard.tutorial.fx.ally.body"] =
                "Play Critical Condition. An Ally attaches to your Active VTuber and stays with it; this one gives +1 PL. You may play two Supports in a Main Phase.",

            ["vcard.tutorial.fx.burn.title"] =
                "Lock for a Burn",

            ["vcard.tutorial.fx.burn.body"] =
                "Lock Juniper: click it on the Backstage and press Lock. The table asks for a card to discard (choose Fire Shield) and a spot to Burn (choose your opponent's Active Spot).",

            ["vcard.tutorial.fx.burnResult.title"] =
                "Burn",

            ["vcard.tutorial.fx.burnResult.body"] =
                "Burn is a status: the VTuber on a Burned spot has 2 less Power Level. The Burn stays on the spot, so your opponent's Active VTuber is weaker now.",

            ["vcard.tutorial.fx.endTurn.title"] =
                "End your turn",

            ["vcard.tutorial.fx.endTurn.body"] =
                "Your tricks are ready. Press “End Main Phase”; your opponent plays next.",

            ["vcard.tutorial.fx.reinforce.title"] =
                "A Reinforcement",

            ["vcard.tutorial.fx.reinforce.body"] =
                "A Reinforcement answers your opponent's move, even in their turn. When they play a Support, a window opens for you: play Reaper to cancel its effect.",

            ["vcard.tutorial.fx.advantage.title"] =
                "Elemental Advantage",

            ["vcard.tutorial.fx.advantage.body"] =
                "Elements beat each other in a ring: Fire beats Grass, Water beats Fire, and so on. Your Fire VTuber faces a Grass one, so it gets +1 PL.",

            ["vcard.tutorial.fx.combat.title"] =
                "Six turns each, then combat",

            ["vcard.tutorial.fx.combat.body"] =
                "Keep pressing “End Main Phase”. After six turns each, the Active VTubers compare Power Level, with Boosts, Allies, Burn and elements all counted.",

            ["vcard.tutorial.fx.result.title"] =
                "You won the combat",

            ["vcard.tutorial.fx.result.body"] =
                "Your Active VTuber had more Power Level, so you score a point. In a normal match three points win, so the game goes on.",

            ["vcard.tutorial.fx.afterCombat.title"] =
                "After combat",

            ["vcard.tutorial.fx.afterCombat.body"] =
                "Both Active VTubers are discarded with their Allies, and a Backstage VTuber steps up: Juniper is your Active VTuber now. Locked cards unlock, and hands shrink to seven cards.",

            ["vcard.tutorial.fx.roundTwo.title"] =
                "Round two",

            ["vcard.tutorial.fx.roundTwo.body"] =
                "The winner of the combat begins round two, and the turn count starts again. You lead 1–0: be the first to three points!",
        };

    private static readonly IReadOnlyDictionary<string, string> German =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "Wie du gewinnst",

            ["vcard.tutorial.goal.body"] =
                "Wer einen Kampf gewinnt, bekommt einen Punkt. In einer normalen Partie gewinnen drei Punkte; diese kurze Lektion braucht nur einen. Beide Punktestände stehen auf den Tafeln an der Seite.",

            ["vcard.tutorial.hand.title"] =
                "Deine Hand",

            ["vcard.tutorial.hand.body"] =
                "Du startest mit sieben Karten und ziehst in jedem Zug eine weitere. Nur du siehst sie. Gleich klickst du hier eine Karte an, um sie auszuspielen.",

            ["vcard.tutorial.boardSetup.title"] =
                "Aufbau des Spielfelds",

            ["vcard.tutorial.boardSetup.body"] =
                "Vor dem ersten Zug hat jeder einen VTuber mit Power Level 8 verdeckt auf den aktiven Platz gelegt, den beleuchteten Platz vorne. Deiner wurde zu Beginn deines Zuges aufgedeckt; der deines Gegners bleibt bis zu dessen erstem Zug verdeckt. Nur der aktive VTuber kämpft.",

            ["vcard.tutorial.powerLevel.title"] =
                "Power Level",

            ["vcard.tutorial.powerLevel.body"] =
                "Die Zahl in der runden Scheibe auf einer Karte ist ihr Power Level (PL). Im Kampf gewinnt der aktive VTuber mit dem höheren PL. Es beginnt beim gedruckten Wert und ändert sich durch das, was um die Karte herum liegt.",

            ["vcard.tutorial.playMascot.title"] =
                "Ein Maskottchen dazu",

            ["vcard.tutorial.playMascot.body"] =
                "Spiele Pestonini aus: Tippe sie in deiner Hand an und drücke dann das runde, leuchtende Symbol über der Karte. Ein Maskottchen kommt auf den Maskottchen-Platz neben deinem aktiven VTuber. Es kämpft nie, es unterstützt den VTuber.",

            ["vcard.tutorial.elementBonus.title"] =
                "Gleiches Element: +1",

            ["vcard.tutorial.elementBonus.body"] =
                "Pestonini und Monarch sind beide Wasser. Ein Maskottchen mit demselben Element gibt dem aktiven VTuber +1 PL. Die Scheibe wird grün und zeigt das +1.",

            ["vcard.tutorial.playBackstage.title"] =
                "Backstage",

            ["vcard.tutorial.playBackstage.body"] =
                "Spiele deinen zweiten Monarch aus. Er kommt auf einen Backstage-Platz hinter deinem aktiven VTuber; es gibt vier. Backstage-VTuber kämpfen nicht, entscheiden aber einen Gleichstand, und einer rückt nach dem Kampf nach.",

            ["vcard.tutorial.evolve.title"] =
                "Entwickeln",

            ["vcard.tutorial.evolve.body"] =
                "Spiele den Monarch mit Power Level 9 auf deinen aktiven Monarch. Beim Entwickeln tritt die höhere Stufe an die Stelle der niedrigeren, auf demselben Platz. Von 8 auf 9 ziehst du außerdem eine Karte.",

            ["vcard.tutorial.supports.title"] =
                "Supports",

            ["vcard.tutorial.supports.body"] =
                "Supports sind die Karten, die kein VTuber, Maskottchen oder World sind; du darfst in jeder Hauptphase zwei ausspielen. Ein Boost wirkt einmal und wird abgelegt, ein Ally hängt an einem VTuber, eine Reinforcement antwortet auf einen Zug deines Gegners. Lektion 2 spielt alle drei.",

            ["vcard.tutorial.worldSpot.title"] =
                "Die geteilte World",

            ["vcard.tutorial.worldSpot.body"] =
                "Spiele Shimmering Depths aus. Eine World kommt auf den World-Platz, der beiden Spielern gehört; eine neue World ersetzt die alte. Ihr Text wirkt nach dem Kampf, aber diese kurze Lektion endet vorher.",

            ["vcard.tutorial.endTurn.title"] =
                "Zug beenden",

            ["vcard.tutorial.endTurn.body"] =
                "Karten spielst du nur in deiner Hauptphase. Wenn du fertig bist, drücke „Hauptphase beenden“; die anderen Phasen laufen von selbst. Dann ist dein Gegner dran.",

            ["vcard.tutorial.combat.title"] =
                "Kampf nach je sechs Zügen",

            ["vcard.tutorial.combat.body"] =
                "Beende weiter deine Züge. Haben beide sechs gemacht, kommt der Kampf: Die aktiven VTuber vergleichen ihr Power Level, und das höhere gewinnt. Deine Tafel zählt deine restlichen Züge.",

            ["vcard.tutorial.point.title"] =
                "Du hast den Kampf gewonnen",

            ["vcard.tutorial.point.body"] =
                "Dein Power Level war höher, also bekommst du einen Punkt. In diesem kurzen Format gewinnt das die Partie.",

            ["vcard.tutorial.done.title"] =
                "Das war ein ganzes Spiel",

            ["vcard.tutorial.done.body"] =
                "Punkte, Plätze, Power Level, Entwickeln und Kampf: Das ist das Spiel. In einer normalen Partie werden nach dem Kampf beide aktiven VTuber abgelegt, ein Backstage-VTuber rückt nach, und ihr spielt bis drei Punkte weiter. Lektion 2 zeigt Effekte und Tricks.",

            ["vcard.tutorial.fx.intro.title"] =
                "Effekte und Tricks",

            ["vcard.tutorial.fx.intro.body"] =
                "Die meisten Karten haben einen Effekt, ein Schild nennt seine Art: Snap wirkt beim Ausspielen, Lock beim Sperren der Karte, Passive solange seine Bedingung gilt. Jetzt setzt du sie gegen einen Pflanzen-Gegner ein.",

            ["vcard.tutorial.fx.lock.title"] =
                "Sperre Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Klicke Ikumi an und drücke den runden Sperren-Knopf; die Karte dreht sich quer und ihr Lock-Effekt wirkt einmal. Er wirft eine Münze (ein Crit): Bei Kopf fragt der Tisch, wer +1 PL bekommt – wähle Ikumi.",

            ["vcard.tutorial.fx.crit.title"] =
                "Crit: ein Münzwurf",

            ["vcard.tutorial.fx.crit.body"] =
                "Ein Crit ist ein Münzwurf: Kopf ist ein Erfolg und der Effekt wirkt, Zahl ist ein Fehlschlag und nichts passiert. Das Protokoll zeigt, wie deine Münze gefallen ist.",

            ["vcard.tutorial.fx.backstage.title"] =
                "Backstage",

            ["vcard.tutorial.fx.backstage.body"] =
                "Spiele Hunter's Moon Juniper auf den Backstage. Ein Backstage-VTuber kämpft nicht, kann aber auch sperren, und er rückt nach dem Kampf nach.",

            ["vcard.tutorial.fx.boost.title"] =
                "Ein Boost",

            ["vcard.tutorial.fx.boost.body"] =
                "Spiele Double Down aus. Ein Boost wirkt sofort beim Ausspielen und wird dann abgelegt. Dieser gibt zwei deiner VTuber +1 PL.",

            ["vcard.tutorial.fx.ally.title"] =
                "Ein Ally",

            ["vcard.tutorial.fx.ally.body"] =
                "Spiele Critical Condition aus. Ein Ally hängt sich an deinen aktiven VTuber und bleibt bei ihm; dieser gibt +1 PL. Du darfst in einer Hauptphase zwei Supports ausspielen.",

            ["vcard.tutorial.fx.burn.title"] =
                "Sperren für einen Burn",

            ["vcard.tutorial.fx.burn.body"] =
                "Sperre Juniper: Klicke ihn auf dem Backstage an und drücke Sperren. Der Tisch fragt nach einer Karte zum Ablegen (wähle Fire Shield) und einem Platz zum Brennen (wähle den aktiven Platz deines Gegners).",

            ["vcard.tutorial.fx.burnResult.title"] =
                "Burn",

            ["vcard.tutorial.fx.burnResult.body"] =
                "Burn ist ein Status: Der VTuber auf einem brennenden Platz hat 2 Power Level weniger. Der Burn bleibt auf dem Platz, also ist der aktive VTuber deines Gegners jetzt schwächer.",

            ["vcard.tutorial.fx.endTurn.title"] =
                "Zug beenden",

            ["vcard.tutorial.fx.endTurn.body"] =
                "Deine Tricks stehen. Drücke „Hauptphase beenden“; dann spielt dein Gegner.",

            ["vcard.tutorial.fx.reinforce.title"] =
                "Eine Reinforcement",

            ["vcard.tutorial.fx.reinforce.body"] =
                "Eine Reinforcement antwortet auf einen Zug deines Gegners, auch in dessen Zug. Spielt er einen Support aus, öffnet sich ein Fenster für dich: Spiele Reaper aus, um seinen Effekt aufzuheben.",

            ["vcard.tutorial.fx.advantage.title"] =
                "Elementvorteil",

            ["vcard.tutorial.fx.advantage.body"] =
                "Die Elemente schlagen sich im Kreis: Feuer schlägt Pflanze, Wasser schlägt Feuer und so weiter. Dein Feuer-VTuber steht einem Pflanzen-VTuber gegenüber und bekommt deshalb +1 PL.",

            ["vcard.tutorial.fx.combat.title"] =
                "Sechs Züge je, dann Kampf",

            ["vcard.tutorial.fx.combat.body"] =
                "Drücke weiter „Hauptphase beenden“. Nach je sechs Zügen vergleichen die aktiven VTuber ihr Power Level; Boosts, Allies, Burn und Elemente zählen mit.",

            ["vcard.tutorial.fx.result.title"] =
                "Du hast den Kampf gewonnen",

            ["vcard.tutorial.fx.result.body"] =
                "Dein aktiver VTuber hatte mehr Power Level, also bekommst du einen Punkt. In einer normalen Partie gewinnen drei Punkte, das Spiel geht also weiter.",

            ["vcard.tutorial.fx.afterCombat.title"] =
                "Nach dem Kampf",

            ["vcard.tutorial.fx.afterCombat.body"] =
                "Beide aktiven VTuber werden mit ihren Allies abgelegt, und ein Backstage-VTuber rückt nach: Juniper ist jetzt dein aktiver VTuber. Gesperrte Karten werden entsperrt, und die Hände schrumpfen auf sieben Karten.",

            ["vcard.tutorial.fx.roundTwo.title"] =
                "Runde zwei",

            ["vcard.tutorial.fx.roundTwo.body"] =
                "Der Gewinner des Kampfes beginnt Runde zwei, und die Zugzählung beginnt von vorn. Du führst 1:0 – sei der Erste mit drei Punkten!",
        };

    private static readonly IReadOnlyDictionary<string, string> Spanish =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "Cómo se gana",

            ["vcard.tutorial.goal.body"] =
                "Quien gana un combate consigue un punto. En una partida normal ganan tres puntos; esta lección corta solo necesita uno. Las dos puntuaciones están en los paneles laterales.",

            ["vcard.tutorial.hand.title"] =
                "Tu mano",

            ["vcard.tutorial.hand.body"] =
                "Empiezas con siete cartas y robas una más en cada turno. Solo tú puedes verlas. Enseguida harás clic aquí en una carta para jugarla.",

            ["vcard.tutorial.boardSetup.title"] =
                "Preparación del tablero",

            ["vcard.tutorial.boardSetup.body"] =
                "Antes del primer turno, cada jugador puso boca abajo un VTuber de Power Level 8 en el puesto activo, el puesto iluminado de delante. El tuyo se giró al empezar tu turno; el de tu rival sigue oculto hasta su primer turno. Solo combate el VTuber activo.",

            ["vcard.tutorial.powerLevel.title"] =
                "Power Level",

            ["vcard.tutorial.powerLevel.body"] =
                "El número del disco redondo de una carta es su Power Level (PL). En el combate gana el VTuber activo con más PL. Empieza en el valor impreso y cambia según lo que rodea a la carta.",

            ["vcard.tutorial.playMascot.title"] =
                "Añade una mascota",

            ["vcard.tutorial.playMascot.body"] =
                "Juega Pestonini: toca la carta en tu mano y pulsa el símbolo redondo y brillante que aparece encima. Una mascota va al puesto de mascota, junto a tu VTuber activo. Nunca combate; apoya al VTuber.",

            ["vcard.tutorial.elementBonus.title"] =
                "Mismo elemento: +1",

            ["vcard.tutorial.elementBonus.body"] =
                "Pestonini y Monarch son ambos de Agua. Una mascota del mismo elemento da +1 PL al VTuber activo. Su disco se vuelve verde y muestra el +1.",

            ["vcard.tutorial.playBackstage.title"] =
                "Backstage",

            ["vcard.tutorial.playBackstage.body"] =
                "Juega tu segundo Monarch. Va a un puesto de Backstage detrás de tu VTuber activo; hay cuatro. Los VTubers del Backstage no combaten, pero deciden un empate y uno de ellos avanza tras el combate.",

            ["vcard.tutorial.evolve.title"] =
                "Evolucionar",

            ["vcard.tutorial.evolve.body"] =
                "Juega el Monarch de Power Level 9 sobre tu Monarch activo. Al evolucionar, la forma superior ocupa el lugar de la inferior, en el mismo puesto. Al pasar de 8 a 9 robas además una carta.",

            ["vcard.tutorial.supports.title"] =
                "Apoyos",

            ["vcard.tutorial.supports.body"] =
                "Los Apoyos son las cartas que no son VTuber, mascota ni Mundo; puedes jugar dos en cada fase principal. Un Boost actúa una vez y se descarta, un Ally se une a un VTuber y una Reinforcement responde a una jugada de tu rival. La lección 2 usa las tres.",

            ["vcard.tutorial.worldSpot.title"] =
                "El Mundo compartido",

            ["vcard.tutorial.worldSpot.body"] =
                "Juega Shimmering Depths. Un Mundo va al puesto de Mundo, que es de ambos jugadores; un Mundo nuevo sustituye al anterior. Su texto actúa tras el combate, pero esta lección corta termina antes.",

            ["vcard.tutorial.endTurn.title"] =
                "Termina tu turno",

            ["vcard.tutorial.endTurn.body"] =
                "Solo juegas cartas en tu fase principal. Cuando termines, pulsa «Terminar fase principal»; las demás fases pasan solas. Luego juega tu rival.",

            ["vcard.tutorial.combat.title"] =
                "Combate tras seis turnos cada uno",

            ["vcard.tutorial.combat.body"] =
                "Sigue terminando tus turnos. Cuando ambos hayáis jugado seis, llega el combate: los VTubers activos comparan su Power Level y gana el más alto. Tu panel cuenta los turnos que te quedan.",

            ["vcard.tutorial.point.title"] =
                "Has ganado el combate",

            ["vcard.tutorial.point.body"] =
                "Tu Power Level era más alto, así que consigues un punto. En este formato corto, eso gana la partida.",

            ["vcard.tutorial.done.title"] =
                "Esa fue una partida completa",

            ["vcard.tutorial.done.body"] =
                "Puntos, puestos, Power Level, evolución y combate: eso es el juego. En una partida normal, tras el combate se descartan los dos VTubers activos, uno del Backstage avanza y se sigue hasta tres puntos. La lección 2 enseña efectos y trucos.",

            ["vcard.tutorial.fx.intro.title"] =
                "Efectos y trucos",

            ["vcard.tutorial.fx.intro.body"] =
                "La mayoría de las cartas tienen un efecto, y una etiqueta indica su tipo: Snap actúa al jugar la carta, Lock al bloquearla y Passive mientras se cumple su condición. Ahora los usarás contra un rival de Planta.",

            ["vcard.tutorial.fx.lock.title"] =
                "Bloquea a Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Haz clic en Ikumi y pulsa el botón redondo de bloquear; la carta se gira de lado y su efecto Lock actúa una vez. Lanza una moneda (un Crit): si sale cara, la mesa pregunta quién recibe +1 PL; elige a Ikumi.",

            ["vcard.tutorial.fx.crit.title"] =
                "Crit: lanzar una moneda",

            ["vcard.tutorial.fx.crit.body"] =
                "Un Crit es lanzar una moneda: cara es un éxito y el efecto se cumple, cruz es un fallo y no pasa nada. El registro muestra cómo cayó tu moneda.",

            ["vcard.tutorial.fx.backstage.title"] =
                "Backstage",

            ["vcard.tutorial.fx.backstage.body"] =
                "Juega Hunter's Moon Juniper en el Backstage. Un VTuber del Backstage no combate, pero también puede bloquearse, y avanza tras el combate.",

            ["vcard.tutorial.fx.boost.title"] =
                "Un Boost",

            ["vcard.tutorial.fx.boost.body"] =
                "Juega Double Down. Un Boost actúa en cuanto se juega y luego se descarta. Este da +1 PL a dos de tus VTubers.",

            ["vcard.tutorial.fx.ally.title"] =
                "Un Ally",

            ["vcard.tutorial.fx.ally.body"] =
                "Juega Critical Condition. Un Ally se une a tu VTuber activo y se queda con él; este da +1 PL. Puedes jugar dos Apoyos en una fase principal.",

            ["vcard.tutorial.fx.burn.title"] =
                "Bloquea para un Burn",

            ["vcard.tutorial.fx.burn.body"] =
                "Bloquea a Juniper: haz clic en él en el Backstage y pulsa Bloquear. La mesa pide una carta que descartar (elige Fire Shield) y un puesto que quemar (elige el puesto activo de tu rival).",

            ["vcard.tutorial.fx.burnResult.title"] =
                "Burn",

            ["vcard.tutorial.fx.burnResult.body"] =
                "Burn es un estado: el VTuber en un puesto quemado tiene 2 Power Level menos. El Burn se queda en el puesto, así que el VTuber activo de tu rival es ahora más débil.",

            ["vcard.tutorial.fx.endTurn.title"] =
                "Termina tu turno",

            ["vcard.tutorial.fx.endTurn.body"] =
                "Tus trucos están listos. Pulsa «Terminar fase principal»; luego juega tu rival.",

            ["vcard.tutorial.fx.reinforce.title"] =
                "Una Reinforcement",

            ["vcard.tutorial.fx.reinforce.body"] =
                "Una Reinforcement responde a una jugada de tu rival, incluso en su turno. Cuando juegue un Apoyo, se abre una ventana para ti: juega Reaper para cancelar su efecto.",

            ["vcard.tutorial.fx.advantage.title"] =
                "Ventaja elemental",

            ["vcard.tutorial.fx.advantage.body"] =
                "Los elementos se vencen en círculo: Fuego vence a Planta, Agua vence a Fuego, y así sucesivamente. Tu VTuber de Fuego se enfrenta a uno de Planta, así que recibe +1 PL.",

            ["vcard.tutorial.fx.combat.title"] =
                "Seis turnos cada uno, luego combate",

            ["vcard.tutorial.fx.combat.body"] =
                "Sigue pulsando «Terminar fase principal». Tras seis turnos cada uno, los VTubers activos comparan su Power Level; cuentan Boosts, Allies, Burn y elementos.",

            ["vcard.tutorial.fx.result.title"] =
                "Has ganado el combate",

            ["vcard.tutorial.fx.result.body"] =
                "Tu VTuber activo tenía más Power Level, así que consigues un punto. En una partida normal ganan tres puntos, así que el juego continúa.",

            ["vcard.tutorial.fx.afterCombat.title"] =
                "Después del combate",

            ["vcard.tutorial.fx.afterCombat.body"] =
                "Los dos VTubers activos se descartan con sus Allies y uno del Backstage avanza: Juniper es ahora tu VTuber activo. Las cartas bloqueadas se desbloquean y las manos bajan a siete cartas.",

            ["vcard.tutorial.fx.roundTwo.title"] =
                "Segunda ronda",

            ["vcard.tutorial.fx.roundTwo.body"] =
                "El ganador del combate empieza la segunda ronda y la cuenta de turnos vuelve a empezar. Vas ganando 1–0: ¡sé el primero en llegar a tres puntos!",
        };

    private static readonly IReadOnlyDictionary<string, string> Japanese =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "勝ち方",

            ["vcard.tutorial.goal.body"] =
                "戦闘に勝つと1ポイントを得ます。通常の試合は3ポイントで勝ちですが、この短いレッスンは1ポイントで終わります。両者のポイントは横のパネルにあります。",

            ["vcard.tutorial.hand.title"] =
                "手札",

            ["vcard.tutorial.hand.body"] =
                "最初に7枚を持ち、ターンごとに1枚引きます。手札は自分にしか見えません。この後ここでカードをクリックしてプレイします。",

            ["vcard.tutorial.boardSetup.title"] =
                "ボードの準備",

            ["vcard.tutorial.boardSetup.body"] =
                "最初のターンの前に、各プレイヤーはPower Level 8のVTuberを手前の光るアクティブスポットに裏向きで置きました。あなたのVTuberはターン開始時に表になり、相手のVTuberは相手の最初のターンまで裏向きです。戦うのはアクティブVTuberだけです。",

            ["vcard.tutorial.powerLevel.title"] =
                "Power Level",

            ["vcard.tutorial.powerLevel.body"] =
                "カードの丸い円盤の数字がPower Level（PL）です。戦闘ではアクティブVTuberのPLが高い方が勝ちます。印刷された値から始まり、周りの状況で変わります。",

            ["vcard.tutorial.playMascot.title"] =
                "マスコットを追加",

            ["vcard.tutorial.playMascot.body"] =
                "Pestoniniをプレイしましょう。手札のカードをタップして、カードの上に出る光る丸いマークを押します。マスコットは横のマスコットスポットに置かれ、戦闘はせずにVTuberを支えます。",

            ["vcard.tutorial.elementBonus.title"] =
                "同じ属性で+1",

            ["vcard.tutorial.elementBonus.body"] =
                "PestoniniとMonarchはどちらも水属性です。同じ属性のマスコットはアクティブVTuberに+1 PLを与えます。円盤が緑になり、+1が表示されます。",

            ["vcard.tutorial.playBackstage.title"] =
                "バックステージ",

            ["vcard.tutorial.playBackstage.body"] =
                "2枚目のMonarchをプレイしましょう。アクティブVTuberの後ろのバックステージスポット（全部で4つ）に置かれます。バックステージのVTuberは戦闘しませんが、引き分けを決め、戦闘後に1体が前に出ます。",

            ["vcard.tutorial.evolve.title"] =
                "進化",

            ["vcard.tutorial.evolve.body"] =
                "Power Level 9のMonarchを、アクティブのMonarchの上にプレイしましょう。進化すると同じスポットで下位の形態が上位に置き換わります。8から9への進化ではカードも1枚引きます。",

            ["vcard.tutorial.supports.title"] =
                "サポート",

            ["vcard.tutorial.supports.body"] =
                "サポートはVTuber・マスコット・ワールド以外のカードで、メインフェイズに2枚までプレイできます。Boostは1回働いて捨てられ、AllyはVTuberに付き、Reinforcementは相手の行動に応えます。レッスン2で3つとも使います。",

            ["vcard.tutorial.worldSpot.title"] =
                "共有のワールド",

            ["vcard.tutorial.worldSpot.body"] =
                "Shimmering Depthsをプレイしましょう。ワールドは両プレイヤー共有のワールドスポットに置かれ、新しいワールドは古いものと入れ替わります。効果は戦闘後に働きますが、この短いレッスンはその前に終わります。",

            ["vcard.tutorial.endTurn.title"] =
                "ターンを終える",

            ["vcard.tutorial.endTurn.body"] =
                "カードをプレイできるのはメインフェイズだけです。終わったら「メインフェイズを終了」を押してください。他のフェイズは自動で進み、次は相手のターンです。",

            ["vcard.tutorial.combat.title"] =
                "お互い6ターン後に戦闘",

            ["vcard.tutorial.combat.body"] =
                "ターンを終え続けてください。お互い6ターン行うと戦闘です。アクティブVTuberのPower Levelを比べて高い方が勝ち、パネルに残りのターン数が出ます。",

            ["vcard.tutorial.point.title"] =
                "戦闘に勝利",

            ["vcard.tutorial.point.body"] =
                "あなたのPower Levelの方が高かったので1ポイントを得ました。この短い形式ではそれで勝利です。",

            ["vcard.tutorial.done.title"] =
                "これで1試合",

            ["vcard.tutorial.done.body"] =
                "ポイント、スポット、Power Level、進化、戦闘がゲームです。通常の試合では戦闘後に両方のアクティブVTuberが捨てられ、バックステージの1体が前に出て、3ポイントまで続けます。レッスン2では効果とテクニックを学びます。",

            ["vcard.tutorial.fx.intro.title"] =
                "効果とテクニック",

            ["vcard.tutorial.fx.intro.body"] =
                "多くのカードには効果があり、ラベルがその種類を示します。Snapはプレイしたとき、Lockはロックしたとき、Passiveは条件を満たす間働きます。草属性の相手にこれらを使ってみましょう。",

            ["vcard.tutorial.fx.lock.title"] =
                "Ikumiをロック",

            ["vcard.tutorial.fx.lock.body"] =
                "Ikumiをクリックして丸いロックボタンを押します。カードは横向きになり、Lock効果が1回働きます。コインを投げ（Crit）、表が出たら誰に+1 PLかを聞かれるので、Ikumiを選びます。",

            ["vcard.tutorial.fx.crit.title"] =
                "Crit：コイン投げ",

            ["vcard.tutorial.fx.crit.body"] =
                "Critはコイン投げです。表は成功で効果が働き、裏は失敗で何も起きません。コインの結果はログで確認できます。",

            ["vcard.tutorial.fx.backstage.title"] =
                "バックステージ",

            ["vcard.tutorial.fx.backstage.body"] =
                "Hunter's Moon Juniperをバックステージにプレイしましょう。バックステージのVTuberは戦闘しませんがロックはでき、戦闘後に前に出ます。",

            ["vcard.tutorial.fx.boost.title"] =
                "Boost",

            ["vcard.tutorial.fx.boost.body"] =
                "Double Downをプレイしましょう。Boostはプレイした瞬間に働き、その後捨てられます。これはあなたのVTuber2体に+1 PLを与えます。",

            ["vcard.tutorial.fx.ally.title"] =
                "Ally",

            ["vcard.tutorial.fx.ally.body"] =
                "Critical Conditionをプレイしましょう。AllyはアクティブVTuberに付いたままになり、これは+1 PLを与えます。メインフェイズにサポートは2枚までです。",

            ["vcard.tutorial.fx.burn.title"] =
                "ロックしてBurn",

            ["vcard.tutorial.fx.burn.body"] =
                "Juniperをロックします。バックステージでクリックしてロックを押してください。捨てるカード（Fire Shield）と、Burnを置くスポット（相手のアクティブスポット）を聞かれます。",

            ["vcard.tutorial.fx.burnResult.title"] =
                "Burn",

            ["vcard.tutorial.fx.burnResult.body"] =
                "Burnは状態異常です。BurnのスポットにいるVTuberはPower Levelが2下がります。Burnはスポットに残るので、相手のアクティブVTuberは弱くなりました。",

            ["vcard.tutorial.fx.endTurn.title"] =
                "ターンを終える",

            ["vcard.tutorial.fx.endTurn.body"] =
                "仕込みは完了です。「メインフェイズを終了」を押すと、相手の番になります。",

            ["vcard.tutorial.fx.reinforce.title"] =
                "Reinforcement",

            ["vcard.tutorial.fx.reinforce.body"] =
                "Reinforcementは相手の行動に、相手のターン中でも応えられます。相手がサポートをプレイすると窓が開くので、Reaperをプレイしてその効果を打ち消しましょう。",

            ["vcard.tutorial.fx.advantage.title"] =
                "属性の有利",

            ["vcard.tutorial.fx.advantage.body"] =
                "属性は輪になって互いに勝ちます。炎は草に、水は炎に勝つ、という具合です。あなたの炎VTuberは草VTuberと向かい合っているので+1 PLです。",

            ["vcard.tutorial.fx.combat.title"] =
                "お互い6ターン、そして戦闘",

            ["vcard.tutorial.fx.combat.body"] =
                "「メインフェイズを終了」を押し続けてください。お互い6ターン後、アクティブVTuberのPower Levelを比べます。Boost、Ally、Burn、属性もすべて含まれます。",

            ["vcard.tutorial.fx.result.title"] =
                "戦闘に勝利",

            ["vcard.tutorial.fx.result.body"] =
                "あなたのアクティブVTuberのPower Levelが高かったので1ポイントを得ました。通常の試合は3ポイントで勝ちなので、ゲームは続きます。",

            ["vcard.tutorial.fx.afterCombat.title"] =
                "戦闘後",

            ["vcard.tutorial.fx.afterCombat.body"] =
                "両方のアクティブVTuberはAllyごと捨てられ、バックステージの1体が前に出ます。Juniperがあなたのアクティブです。ロックしたカードはアンロックされ、手札は7枚まで減らします。",

            ["vcard.tutorial.fx.roundTwo.title"] =
                "ラウンド2",

            ["vcard.tutorial.fx.roundTwo.body"] =
                "戦闘に勝った人がラウンド2を始め、ターン数は最初から数え直します。あなたが1対0でリード。先に3ポイントを取りましょう！",
        };

    private static readonly IReadOnlyDictionary<string, string> SimplifiedChinese =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "如何获胜",

            ["vcard.tutorial.goal.body"] =
                "赢得一场战斗就得1分。普通比赛先得3分获胜，这节短课只需要1分。双方分数显示在两侧的面板上。",

            ["vcard.tutorial.hand.title"] =
                "你的手牌",

            ["vcard.tutorial.hand.body"] =
                "你开局有七张牌，每回合再抓一张。只有你能看到它们。稍后你会在这里点击一张牌来打出。",

            ["vcard.tutorial.boardSetup.title"] =
                "布置场地",

            ["vcard.tutorial.boardSetup.body"] =
                "第一回合前，每位玩家都把一张 Power Level 为8的VTuber面朝下放在前方被照亮的主场。你的在回合开始时翻开，对手的要到其第一回合才翻开。只有主场VTuber参加战斗。",

            ["vcard.tutorial.powerLevel.title"] =
                "Power Level",

            ["vcard.tutorial.powerLevel.body"] =
                "卡牌上圆盘里的数字就是它的 Power Level（PL）。战斗时，主场VTuber中PL更高者获胜。它从印刷数值开始，并随周围的情况变化。",

            ["vcard.tutorial.playMascot.title"] =
                "加入吉祥物",

            ["vcard.tutorial.playMascot.body"] =
                "打出 Pestonini：在手牌中点击它，再按卡牌上方发光的圆形图标。吉祥物会放到主场VTuber旁边的吉祥物位。它从不战斗，只负责支援VTuber。",

            ["vcard.tutorial.elementBonus.title"] =
                "同属性：+1",

            ["vcard.tutorial.elementBonus.body"] =
                "Pestonini 和 Monarch 都是水属性。同属性的吉祥物会给主场VTuber +1 PL。圆盘会变绿并显示 +1。",

            ["vcard.tutorial.playBackstage.title"] =
                "后台",

            ["vcard.tutorial.playBackstage.body"] =
                "打出你的第二张 Monarch。它会进入主场VTuber身后的后台位，共有四个。后台的VTuber不参加战斗，但会决定平局，战斗后还会有一名补位上前。",

            ["vcard.tutorial.evolve.title"] =
                "进化",

            ["vcard.tutorial.evolve.body"] =
                "把 Power Level 9 的 Monarch 打在你主场的 Monarch 上。进化时，较高的形态在同一位置取代较低的形态。从8进化到9还会抓一张牌。",

            ["vcard.tutorial.supports.title"] =
                "支援牌",

            ["vcard.tutorial.supports.body"] =
                "支援牌是除VTuber、吉祥物和世界以外的牌，每个主要阶段最多打出两张。Boost 生效一次后弃置，Ally 附在VTuber上，Reinforcement 用来回应对手的行动。第2课会用到这三种。",

            ["vcard.tutorial.worldSpot.title"] =
                "共享的世界",

            ["vcard.tutorial.worldSpot.body"] =
                "打出 Shimmering Depths。世界牌放在双方共享的世界位，新的世界会取代旧的。它的效果在战斗后生效，但这节短课在那之前就结束了。",

            ["vcard.tutorial.endTurn.title"] =
                "结束回合",

            ["vcard.tutorial.endTurn.body"] =
                "只能在主要阶段打牌。完成后按“结束主要阶段”；其他阶段会自动进行，然后轮到对手。",

            ["vcard.tutorial.combat.title"] =
                "各六回合后战斗",

            ["vcard.tutorial.combat.body"] =
                "继续结束你的回合。双方各进行六回合后进入战斗：主场VTuber比较 Power Level，较高者获胜。你的面板会显示剩余回合数。",

            ["vcard.tutorial.point.title"] =
                "你赢得了战斗",

            ["vcard.tutorial.point.body"] =
                "你的 Power Level 更高，所以得到1分。在这个短赛制中，这就赢下了比赛。",

            ["vcard.tutorial.done.title"] =
                "这就是一整局",

            ["vcard.tutorial.done.body"] =
                "分数、位置、Power Level、进化和战斗：这就是游戏。普通比赛中，战斗后双方主场VTuber都会被弃置，一名后台VTuber补位，然后一直打到3分。第2课将介绍效果和技巧。",

            ["vcard.tutorial.fx.intro.title"] =
                "效果与技巧",

            ["vcard.tutorial.fx.intro.body"] =
                "大多数卡牌都有效果，标签会标明类型：Snap 在打出时生效，Lock 在锁定时生效，Passive 在条件满足期间生效。现在就对草属性对手用用看。",

            ["vcard.tutorial.fx.lock.title"] =
                "锁定 Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "点击 Ikumi 并按圆形的锁定按钮；卡牌横置，它的 Lock 效果生效一次。它会抛一枚硬币（Crit）：正面时牌桌会问谁获得 +1 PL，请选择 Ikumi。",

            ["vcard.tutorial.fx.crit.title"] =
                "Crit：抛硬币",

            ["vcard.tutorial.fx.crit.body"] =
                "Crit 就是抛硬币：正面为成功，效果生效；反面为失败，什么也不会发生。记录里会显示你的硬币结果。",

            ["vcard.tutorial.fx.backstage.title"] =
                "后台",

            ["vcard.tutorial.fx.backstage.body"] =
                "把 Hunter's Moon Juniper 打到后台。后台的VTuber不参加战斗，但同样可以锁定，并会在战斗后补位上前。",

            ["vcard.tutorial.fx.boost.title"] =
                "Boost（增益）",

            ["vcard.tutorial.fx.boost.body"] =
                "打出 Double Down。Boost 在打出的瞬间生效，随后进入弃牌堆。这张牌给你的两名VTuber各 +1 PL。",

            ["vcard.tutorial.fx.ally.title"] =
                "Ally（同伴）",

            ["vcard.tutorial.fx.ally.body"] =
                "打出 Critical Condition。Ally 会附在你的主场VTuber上并一直留着；这张牌给 +1 PL。每个主要阶段最多打出两张支援牌。",

            ["vcard.tutorial.fx.burn.title"] =
                "锁定并施加 Burn",

            ["vcard.tutorial.fx.burn.body"] =
                "锁定 Juniper：在后台点击它并按锁定。牌桌会让你选一张弃牌（选 Fire Shield）和一个要灼烧的位置（选对手的主场）。",

            ["vcard.tutorial.fx.burnResult.title"] =
                "Burn（灼烧）",

            ["vcard.tutorial.fx.burnResult.body"] =
                "Burn 是一种状态：处在被灼烧位置上的VTuber，Power Level 减少2。灼烧留在该位置上，所以对手的主场VTuber现在更弱了。",

            ["vcard.tutorial.fx.endTurn.title"] =
                "结束回合",

            ["vcard.tutorial.fx.endTurn.body"] =
                "你的技巧都准备好了。按“结束主要阶段”；接着轮到对手。",

            ["vcard.tutorial.fx.reinforce.title"] =
                "Reinforcement（增援）",

            ["vcard.tutorial.fx.reinforce.body"] =
                "Reinforcement 可以回应对手的行动，即使在对手的回合。对手打出支援牌时会为你打开一个窗口：打出 Reaper 来取消它的效果。",

            ["vcard.tutorial.fx.advantage.title"] =
                "属性优势",

            ["vcard.tutorial.fx.advantage.body"] =
                "属性按环相互克制：火克草，水克火，依此类推。你的火属性VTuber面对草属性VTuber，因此获得 +1 PL。",

            ["vcard.tutorial.fx.combat.title"] =
                "各六回合，然后战斗",

            ["vcard.tutorial.fx.combat.body"] =
                "继续按“结束主要阶段”。各六回合后，主场VTuber比较 Power Level，Boost、Ally、Burn 和属性都会计算在内。",

            ["vcard.tutorial.fx.result.title"] =
                "你赢得了战斗",

            ["vcard.tutorial.fx.result.body"] =
                "你的主场VTuber Power Level 更高，所以得1分。普通比赛先得3分获胜，所以游戏继续。",

            ["vcard.tutorial.fx.afterCombat.title"] =
                "战斗之后",

            ["vcard.tutorial.fx.afterCombat.body"] =
                "双方的主场VTuber连同 Ally 一起被弃置，一名后台VTuber补位：Juniper 现在是你的主场VTuber。锁定的牌解除锁定，手牌减到七张。",

            ["vcard.tutorial.fx.roundTwo.title"] =
                "第二轮",

            ["vcard.tutorial.fx.roundTwo.body"] =
                "战斗的胜者开始第二轮，回合数重新计算。你以 1–0 领先：率先拿到3分吧！",
        };

    /// <summary>The text for one id, or null when neither the id nor the language is known.</summary>
    public static string? Text(string id, string locale = "en")
    {
        ArgumentNullException.ThrowIfNull(id);

        if (!Catalogues.TryGetValue(locale, out var catalogue))
            return null;

        return catalogue.TryGetValue(id, out var text) ? text : null;
    }

    /// <summary>Every id this build can show, in the base language.</summary>
    public static IReadOnlyCollection<string> Ids => English.Keys.ToList();

    /// <summary>All ids in one language, for a caller that wants to import them.</summary>
    public static IReadOnlyDictionary<string, string> Catalogue(string locale) =>
        Catalogues.TryGetValue(locale, out var catalogue)
            ? catalogue
            : throw new KeyNotFoundException(
                $"No tutorial text for '{locale}'. Known: {string.Join(", ", Locales)}.");
}
