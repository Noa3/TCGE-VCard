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
                "The last turn before combat",

            ["vcard.tutorial.goal.body"] =
                "A round has six turns each, then the VTubers on stage fight. The winner scores a point: that is the number in the glowing gold ring, and this short match needs only one. You join in the very last turn, so everything counts at once.",

            ["vcard.tutorial.rival.title"] =
                "Your opponent goes first",

            ["vcard.tutorial.rival.body"] =
                "Toma evolves: from Power Level 8 to 9.",

            ["vcard.tutorial.curtain.title"] =
                "Now your VTuber",

            ["vcard.tutorial.curtain.body"] =
                "Monarch is still waiting face down on your spot in the middle. She enters the stage as your first turn begins.",

            ["vcard.tutorial.curtain.next"] =
                "Raise the curtain!",

            ["vcard.tutorial.entrance.title"] =
                "Monarch enters",

            ["vcard.tutorial.entrance.body"] =
                "Your turn begins: your VTuber turns face up.",

            ["vcard.tutorial.powerLevel.title"] =
                "8 against 9",

            ["vcard.tutorial.powerLevel.body"] =
                "The number in the round disc is the Power Level (PL), and in combat the higher one wins. Monarch has 8, Toma has 9: like this, you would lose. You have this one turn left, and your hand is good enough to turn it around.",

            ["vcard.tutorial.playMascot.title"] =
                "A Mascot: +1",

            ["vcard.tutorial.playMascot.body"] =
                "Tap Pestonini in your hand, then press the round, glowing play symbol above the card. A Mascot of the same element gives your VTuber +1 PL.",

            ["vcard.tutorial.evolve.title"] =
                "9 to 9: now pull ahead",

            ["vcard.tutorial.evolve.body"] =
                "It is level! Play the Power Level 9 Monarch onto your Monarch: the higher form takes the place of the lower one. Going from 8 to 9 also draws you a card.",

            ["vcard.tutorial.worldSpot.title"] =
                "10 to 9: time for the show",

            ["vcard.tutorial.worldSpot.body"] =
                "You are ahead. Play Shimmering Depths: a World belongs to both players and transforms the whole stage.",

            ["vcard.tutorial.endTurn.title"] =
                "Into combat",

            ["vcard.tutorial.endTurn.body"] =
                "Press “End Main Phase”. This was the round's last turn, so the combat follows at once.",

            ["vcard.tutorial.combat.title"] =
                "Combat!",

            ["vcard.tutorial.combat.body"] =
                "The VTubers on stage compare their Power Level.",

            ["vcard.tutorial.point.title"] =
                "You won!",

            ["vcard.tutorial.point.body"] =
                "10 beats 9: you score the point, and it wins this short match. In a normal match a Backstage VTuber moves up after combat, and you play on to three points. Lesson 2 shows effects and tricks.",

            ["vcard.tutorial.fx.intro.title"] =
                "Effects and tricks",

            ["vcard.tutorial.fx.intro.body"] =
                "Most cards carry an effect, and a label names its type: Snap works when you play the card, Lock when you lock it, Passive while its condition holds. Again, the combat follows right after this turn.",

            ["vcard.tutorial.fx.lock.title"] =
                "Lock Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Click Ikumi and press the round Lock button. The card turns sideways and its Lock effect works once: you draw a card and flip a coin (a Crit).",

            ["vcard.tutorial.fx.critAsk.title"] =
                "Heads! Who gets +1 PL?",

            ["vcard.tutorial.fx.critAsk.body"] =
                "The coin landed on heads, so the Crit works. Click Ikumi, your Active VTuber: the combat is about to start and every Power Level counts.",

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
                "Click Juniper on the Backstage and press Lock. The effect has a price: you discard a card from your hand, and in return a spot of your opponent Burns. The table asks for one after the other.",

            ["vcard.tutorial.fx.discardAsk.title"] =
                "First the price: discard a card",

            ["vcard.tutorial.fx.discardAsk.body"] =
                "To discard means that the card goes from your hand to your discard pile. Click Fire Shield: you have already played two Supports, so you cannot use it this turn anyway.",

            ["vcard.tutorial.fx.burnAsk.title"] =
                "Now the reward: which spot Burns?",

            ["vcard.tutorial.fx.burnAsk.body"] =
                "Click your opponent's Active Spot. The card there fights yours in a moment, and a Burn makes it weaker.",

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
                "Everything counts now",

            ["vcard.tutorial.fx.combat.body"] =
                "Your opponent ends their turn, then the Active VTubers compare Power Level. Boosts, Allies, Burn and elements are all counted.",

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

            ["vcard.tutorial.puzzle.brief.title"] =
                "Final turn",

            ["vcard.tutorial.puzzle.brief.body"] =
                "It is the round's last turn and you are behind: your opponent plays first, then you have one turn before the combat. Every card is yours to play and nothing is pointed at, so find the win!",

            ["vcard.tutorial.puzzle.brief.next"] =
                "Let's go!",

            ["vcard.tutorial.puzzle.sparring.title"] =
                "Your opponent goes first",

            ["vcard.tutorial.puzzle.sparring.body"] =
                "Monarch evolves, and her Mascot joins her. Watch her Power Level climb.",

            ["vcard.tutorial.puzzle.solve.title"] =
                "8 against 11: find the win",

            ["vcard.tutorial.puzzle.solve.body"] =
                "Monarch has 11 PL: Power Level 9, +1 from her Mascot and +1 because Water beats Fire. Your Pirate Trickywi has 8. Play your cards in any order, end your turn when you are ahead, and take a hint if you are stuck.",

            ["vcard.tutorial.puzzle.solve.hint1"] =
                "Look at the elements: they beat each other in a ring, and Monarch is Water.",

            ["vcard.tutorial.puzzle.solve.hint2"] =
                "Water beats Fire, but Electric beats Water. Arielle is Electric: how could she fight instead of Pirate Trickywi?",

            ["vcard.tutorial.puzzle.solve.hint3"] =
                "Play Arielle onto the Backstage, then play Hot Swap and give her the +1. Your Electric Mascot, Electrobytes, does the rest.",

            ["vcard.tutorial.puzzle.solved.title"] =
                "You found it!",

            ["vcard.tutorial.puzzle.solved.body"] =
                "The element ring works both ways: Monarch lost her +1, and Arielle got one. Hot Swap brought the right VTuber forward, and the Mascot that did nothing for Pirate Trickywi counted for her.",
        };

    private static readonly IReadOnlyDictionary<string, string> German =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "Der letzte Zug vor dem Kampf",

            ["vcard.tutorial.goal.body"] =
                "Eine Runde hat sechs Züge je Spieler, dann kämpfen die VTuber auf der Bühne. Wer gewinnt, bekommt einen Punkt: Das ist die Zahl im golden leuchtenden Ring, und diese kurze Partie braucht nur einen. Du steigst im allerletzten Zug ein, ab jetzt zählt alles.",

            ["vcard.tutorial.rival.title"] =
                "Dein Gegner legt vor",

            ["vcard.tutorial.rival.body"] =
                "Toma entwickelt sich: von Power Level 8 auf 9.",

            ["vcard.tutorial.curtain.title"] =
                "Jetzt kommt dein VTuber",

            ["vcard.tutorial.curtain.body"] =
                "Monarch wartet noch verdeckt auf deinem Platz in der Mitte. Zu Beginn deines ersten Zuges kommt sie auf die Bühne.",

            ["vcard.tutorial.curtain.next"] =
                "Bühne frei!",

            ["vcard.tutorial.entrance.title"] =
                "Monarch tritt auf",

            ["vcard.tutorial.entrance.body"] =
                "Dein Zug beginnt: Dein VTuber wird aufgedeckt.",

            ["vcard.tutorial.powerLevel.title"] =
                "8 gegen 9",

            ["vcard.tutorial.powerLevel.body"] =
                "Die Zahl in der runden Scheibe ist das Power Level (PL), und im Kampf gewinnt das höhere. Monarch hat 8, Toma 9: So würdest du verlieren. Dir bleibt dieser eine Zug, und deine Hand ist gut genug, um das zu drehen.",

            ["vcard.tutorial.playMascot.title"] =
                "Ein Maskottchen: +1",

            ["vcard.tutorial.playMascot.body"] =
                "Tippe Pestonini in deiner Hand an und drücke dann das runde, leuchtende Symbol über der Karte. Ein Maskottchen mit demselben Element gibt deinem VTuber +1 PL.",

            ["vcard.tutorial.evolve.title"] =
                "9 zu 9: jetzt vorbeiziehen",

            ["vcard.tutorial.evolve.body"] =
                "Gleichstand! Spiele den Monarch mit Power Level 9 auf deinen Monarch: Die höhere Stufe tritt an die Stelle der niedrigeren. Von 8 auf 9 ziehst du außerdem eine Karte.",

            ["vcard.tutorial.worldSpot.title"] =
                "10 zu 9: Zeit für die Show",

            ["vcard.tutorial.worldSpot.body"] =
                "Du führst. Spiele Shimmering Depths aus: Eine World gehört beiden Spielern und verwandelt die ganze Bühne.",

            ["vcard.tutorial.endTurn.title"] =
                "Auf in den Kampf",

            ["vcard.tutorial.endTurn.body"] =
                "Drücke „Hauptphase beenden“. Das war der letzte Zug der Runde, also folgt der Kampf sofort.",

            ["vcard.tutorial.combat.title"] =
                "Kampf!",

            ["vcard.tutorial.combat.body"] =
                "Die VTuber auf der Bühne vergleichen ihr Power Level.",

            ["vcard.tutorial.point.title"] =
                "Gewonnen!",

            ["vcard.tutorial.point.body"] =
                "10 schlägt 9: Du bekommst den Punkt und gewinnst damit diese kurze Partie. In einer normalen Partie rückt nach dem Kampf ein Backstage-VTuber nach, und ihr spielt bis drei Punkte. Lektion 2 zeigt Effekte und Tricks.",

            ["vcard.tutorial.fx.intro.title"] =
                "Effekte und Tricks",

            ["vcard.tutorial.fx.intro.body"] =
                "Die meisten Karten haben einen Effekt, ein Schild nennt seine Art: Snap wirkt beim Ausspielen, Lock beim Sperren der Karte, Passive solange seine Bedingung gilt. Auch hier folgt gleich nach diesem Zug der Kampf.",

            ["vcard.tutorial.fx.lock.title"] =
                "Sperre Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Klicke Ikumi an und drücke den runden Sperren-Knopf. Die Karte dreht sich quer und ihr Lock-Effekt wirkt einmal: Du ziehst eine Karte und wirfst eine Münze (ein Crit).",

            ["vcard.tutorial.fx.critAsk.title"] =
                "Kopf! Wer bekommt +1 PL?",

            ["vcard.tutorial.fx.critAsk.body"] =
                "Die Münze zeigt Kopf, also wirkt der Crit. Klicke Ikumi an, deinen aktiven VTuber: Gleich kommt der Kampf, und jedes Power Level zählt.",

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
                "Klicke Juniper auf dem Backstage an und drücke Sperren. Der Effekt hat einen Preis: Du wirfst eine Handkarte ab, und dafür brennt ein Platz deines Gegners. Der Tisch fragt dich beides nacheinander.",

            ["vcard.tutorial.fx.discardAsk.title"] =
                "Erst der Preis: Wirf eine Karte ab",

            ["vcard.tutorial.fx.discardAsk.body"] =
                "Abwerfen heißt: Die Karte kommt aus deiner Hand auf deine Ablage. Klicke Fire Shield an. Du hast schon zwei Supports ausgespielt und kannst sie in diesem Zug sowieso nicht mehr nutzen.",

            ["vcard.tutorial.fx.burnAsk.title"] =
                "Jetzt die Belohnung: Welcher Platz brennt?",

            ["vcard.tutorial.fx.burnAsk.body"] =
                "Klicke den aktiven Platz deines Gegners an. Die Karte dort kämpft gleich gegen deine, und ein Burn macht sie schwächer.",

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
                "Jetzt zählt alles",

            ["vcard.tutorial.fx.combat.body"] =
                "Dein Gegner beendet seinen Zug, dann vergleichen die aktiven VTuber ihr Power Level. Boosts, Allies, Burn und Elemente zählen alle mit.",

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

            ["vcard.tutorial.puzzle.brief.title"] =
                "Der letzte Zug",

            ["vcard.tutorial.puzzle.brief.body"] =
                "Es ist der letzte Zug der Runde, und du liegst hinten: Dein Gegner spielt zuerst, dann hast du einen Zug bis zum Kampf. Jede Karte darfst du spielen, nichts wird dir gezeigt – finde den Sieg!",

            ["vcard.tutorial.puzzle.brief.next"] =
                "Los geht's!",

            ["vcard.tutorial.puzzle.sparring.title"] =
                "Dein Gegner zieht zuerst",

            ["vcard.tutorial.puzzle.sparring.body"] =
                "Monarch entwickelt sich, und ihr Maskottchen kommt dazu. Schau zu, wie ihr Power Level steigt.",

            ["vcard.tutorial.puzzle.solve.title"] =
                "8 gegen 11: Finde den Sieg",

            ["vcard.tutorial.puzzle.solve.body"] =
                "Monarch hat 11 PL: Power Level 9, +1 von ihrem Maskottchen und +1, weil Wasser Feuer schlägt. Pirate Trickywi hat 8. Spiele deine Karten in beliebiger Reihenfolge, beende deinen Zug, wenn du vorn liegst, und hol dir einen Tipp, wenn du nicht weiterkommst.",

            ["vcard.tutorial.puzzle.solve.hint1"] =
                "Schau auf die Elemente: Sie schlagen sich im Kreis, und Monarch ist Wasser.",

            ["vcard.tutorial.puzzle.solve.hint2"] =
                "Wasser schlägt Feuer, aber Elektro schlägt Wasser. Arielle ist Elektro: Wie könnte sie statt Pirate Trickywi kämpfen?",

            ["vcard.tutorial.puzzle.solve.hint3"] =
                "Spiele Arielle auf den Backstage, dann Hot Swap, und gib ihr das +1. Dein Elektro-Maskottchen Electrobytes erledigt den Rest.",

            ["vcard.tutorial.puzzle.solved.title"] =
                "Gefunden!",

            ["vcard.tutorial.puzzle.solved.body"] =
                "Der Elementkreis wirkt in beide Richtungen: Monarch hat ihr +1 verloren, und Arielle hat eins bekommen. Hot Swap hat den richtigen VTuber nach vorn geholt, und das Maskottchen, das Pirate Trickywi nichts brachte, zählte für Arielle.",
        };

    private static readonly IReadOnlyDictionary<string, string> Spanish =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "El último turno antes del combate",

            ["vcard.tutorial.goal.body"] =
                "Una ronda tiene seis turnos por jugador; después combaten los VTubers del escenario. Quien gana consigue un punto: es el número del anillo dorado que brilla, y esta partida corta solo necesita uno. Entras en el último turno, así que todo cuenta.",

            ["vcard.tutorial.rival.title"] =
                "Tu rival empieza",

            ["vcard.tutorial.rival.body"] =
                "Toma evoluciona: de Power Level 8 a 9.",

            ["vcard.tutorial.curtain.title"] =
                "Ahora, tu VTuber",

            ["vcard.tutorial.curtain.body"] =
                "Monarch sigue esperando boca abajo en tu puesto del centro. Sale al escenario cuando empieza tu primer turno.",

            ["vcard.tutorial.curtain.next"] =
                "¡Arriba el telón!",

            ["vcard.tutorial.entrance.title"] =
                "Monarch sale a escena",

            ["vcard.tutorial.entrance.body"] =
                "Empieza tu turno: tu VTuber se pone boca arriba.",

            ["vcard.tutorial.powerLevel.title"] =
                "8 contra 9",

            ["vcard.tutorial.powerLevel.body"] =
                "El número del disco redondo es el Power Level (PL), y en el combate gana el más alto. Monarch tiene 8 y Toma 9: así perderías. Te queda este turno, y tu mano es lo bastante buena para darle la vuelta.",

            ["vcard.tutorial.playMascot.title"] =
                "Una mascota: +1",

            ["vcard.tutorial.playMascot.body"] =
                "Toca Pestonini en tu mano y pulsa el símbolo redondo y brillante que aparece encima. Una mascota del mismo elemento da +1 PL a tu VTuber.",

            ["vcard.tutorial.evolve.title"] =
                "9 a 9: ahora adelántate",

            ["vcard.tutorial.evolve.body"] =
                "¡Empate! Juega el Monarch de Power Level 9 sobre tu Monarch: la forma superior ocupa el lugar de la inferior. Al pasar de 8 a 9 robas además una carta.",

            ["vcard.tutorial.worldSpot.title"] =
                "10 a 9: que empiece el show",

            ["vcard.tutorial.worldSpot.body"] =
                "Vas por delante. Juega Shimmering Depths: un Mundo es de ambos jugadores y transforma todo el escenario.",

            ["vcard.tutorial.endTurn.title"] =
                "Al combate",

            ["vcard.tutorial.endTurn.body"] =
                "Pulsa «Terminar fase principal». Era el último turno de la ronda, así que el combate llega enseguida.",

            ["vcard.tutorial.combat.title"] =
                "¡Combate!",

            ["vcard.tutorial.combat.body"] =
                "Los VTubers del escenario comparan su Power Level.",

            ["vcard.tutorial.point.title"] =
                "¡Has ganado!",

            ["vcard.tutorial.point.body"] =
                "10 supera a 9: consigues el punto y con él esta partida corta. En una partida normal, tras el combate sube un VTuber del Backstage y se juega hasta tres puntos. La lección 2 enseña efectos y trucos.",

            ["vcard.tutorial.fx.intro.title"] =
                "Efectos y trucos",

            ["vcard.tutorial.fx.intro.body"] =
                "La mayoría de las cartas tienen un efecto, y una etiqueta indica su tipo: Snap actúa al jugar la carta, Lock al bloquearla y Passive mientras se cumple su condición. También aquí el combate llega justo después de este turno.",

            ["vcard.tutorial.fx.lock.title"] =
                "Bloquea a Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "Haz clic en Ikumi y pulsa el botón redondo de bloquear. La carta se gira de lado y su efecto Lock actúa una vez: robas una carta y lanzas una moneda (un Crit).",

            ["vcard.tutorial.fx.critAsk.title"] =
                "¡Cara! ¿Quién recibe +1 PL?",

            ["vcard.tutorial.fx.critAsk.body"] =
                "Ha salido cara, así que el Crit funciona. Haz clic en Ikumi, tu VTuber activo: el combate está a punto de empezar y cada Power Level cuenta.",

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
                "Haz clic en Juniper en el Backstage y pulsa Bloquear. El efecto tiene un precio: descartas una carta de tu mano y, a cambio, se quema un puesto de tu rival. La mesa te pregunta una cosa después de la otra.",

            ["vcard.tutorial.fx.discardAsk.title"] =
                "Primero el precio: descarta una carta",

            ["vcard.tutorial.fx.discardAsk.body"] =
                "Descartar significa que la carta pasa de tu mano a tu pila de descartes. Haz clic en Fire Shield: ya has jugado dos Apoyos, así que en este turno no podrías usarla.",

            ["vcard.tutorial.fx.burnAsk.title"] =
                "Ahora la recompensa: ¿qué puesto se quema?",

            ["vcard.tutorial.fx.burnAsk.body"] =
                "Haz clic en el puesto activo de tu rival. La carta que hay allí lucha enseguida contra la tuya, y un Burn la debilita.",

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
                "Ahora todo cuenta",

            ["vcard.tutorial.fx.combat.body"] =
                "Tu rival termina su turno y los VTubers activos comparan su Power Level. Cuentan Boosts, Allies, Burn y elementos.",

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

            ["vcard.tutorial.puzzle.brief.title"] =
                "El último turno",

            ["vcard.tutorial.puzzle.brief.body"] =
                "Es el último turno de la ronda y vas por detrás: tu rival juega primero, y luego tienes un turno antes del combate. Puedes jugar cualquier carta y nadie te señala nada, así que ¡encuentra la victoria!",

            ["vcard.tutorial.puzzle.brief.next"] =
                "¡Vamos!",

            ["vcard.tutorial.puzzle.sparring.title"] =
                "Tu rival juega primero",

            ["vcard.tutorial.puzzle.sparring.body"] =
                "Monarch evoluciona y su mascota se une a ella. Mira cómo sube su Power Level.",

            ["vcard.tutorial.puzzle.solve.title"] =
                "8 contra 11: encuentra la victoria",

            ["vcard.tutorial.puzzle.solve.body"] =
                "Monarch tiene 11 PL: Power Level 9, +1 de su mascota y +1 porque Agua vence a Fuego. Tu Pirate Trickywi tiene 8. Juega tus cartas en el orden que quieras, termina tu turno cuando vayas por delante y pide una pista si te atascas.",

            ["vcard.tutorial.puzzle.solve.hint1"] =
                "Fíjate en los elementos: se vencen en círculo, y Monarch es de Agua.",

            ["vcard.tutorial.puzzle.solve.hint2"] =
                "Agua vence a Fuego, pero Eléctrico vence a Agua. Arielle es Eléctrica: ¿cómo podría combatir ella en lugar de Pirate Trickywi?",

            ["vcard.tutorial.puzzle.solve.hint3"] =
                "Juega a Arielle en el Backstage, luego Hot Swap, y dale el +1. Tu mascota eléctrica, Electrobytes, hace el resto.",

            ["vcard.tutorial.puzzle.solved.title"] =
                "¡Lo encontraste!",

            ["vcard.tutorial.puzzle.solved.body"] =
                "El círculo de elementos funciona en ambos sentidos: Monarch perdió su +1 y Arielle ganó uno. Hot Swap trajo al VTuber adecuado al frente, y la mascota que no hacía nada por Pirate Trickywi contó para Arielle.",
        };

    private static readonly IReadOnlyDictionary<string, string> Japanese =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "戦闘前の最後のターン",

            ["vcard.tutorial.goal.body"] =
                "1ラウンドはお互い6ターンで、その後ステージのVTuberが戦います。勝てば1ポイント、それが金色に光るリングの数字で、この短い試合は1ポイントで勝利です。あなたは最後のターンから参加するので、すべての一手が大事です。",

            ["vcard.tutorial.rival.title"] =
                "相手が先に動く",

            ["vcard.tutorial.rival.body"] =
                "Tomaが進化します。Power Levelが8から9に上がります。",

            ["vcard.tutorial.curtain.title"] =
                "次はあなたのVTuber",

            ["vcard.tutorial.curtain.body"] =
                "Monarchは中央のスポットで裏向きのまま待っています。あなたの最初のターンが始まるとステージに登場します。",

            ["vcard.tutorial.curtain.next"] =
                "開演！",

            ["vcard.tutorial.entrance.title"] =
                "Monarch登場",

            ["vcard.tutorial.entrance.body"] =
                "あなたのターンが始まり、VTuberが表になります。",

            ["vcard.tutorial.powerLevel.title"] =
                "8対9",

            ["vcard.tutorial.powerLevel.body"] =
                "丸いディスクの数字がPower Level（PL）で、戦闘では高い方が勝ちます。Monarchは8、Tomaは9なので、このままでは負けます。残りはこの1ターンですが、手札で逆転できます。",

            ["vcard.tutorial.playMascot.title"] =
                "マスコットで+1",

            ["vcard.tutorial.playMascot.body"] =
                "手札のPestoniniをタップして、カードの上に出る光る丸いマークを押しましょう。同じ属性のマスコットはVTuberに+1 PLを与えます。",

            ["vcard.tutorial.evolve.title"] =
                "9対9、ここで抜き出す",

            ["vcard.tutorial.evolve.body"] =
                "同点です！Power Level 9のMonarchを自分のMonarchの上にプレイしましょう。下位の形態が上位に置き換わり、8から9への進化ではカードも1枚引きます。",

            ["vcard.tutorial.worldSpot.title"] =
                "10対9、ショータイム",

            ["vcard.tutorial.worldSpot.body"] =
                "あなたがリードしています。Shimmering Depthsをプレイしましょう。ワールドは両プレイヤー共有で、ステージ全体の姿を変えます。",

            ["vcard.tutorial.endTurn.title"] =
                "いざ戦闘へ",

            ["vcard.tutorial.endTurn.body"] =
                "「メインフェイズを終了」を押しましょう。これがラウンド最後のターンなので、すぐに戦闘が始まります。",

            ["vcard.tutorial.combat.title"] =
                "戦闘！",

            ["vcard.tutorial.combat.body"] =
                "ステージのVTuberがPower Levelを比べます。",

            ["vcard.tutorial.point.title"] =
                "勝利！",

            ["vcard.tutorial.point.body"] =
                "10対9であなたの勝ち、1ポイントを得てこの短い試合に勝ちました。通常の試合では戦闘後にバックステージのVTuberが前に出て、3ポイントまで続きます。レッスン2では効果とテクニックを学びます。",

            ["vcard.tutorial.fx.intro.title"] =
                "効果とテクニック",

            ["vcard.tutorial.fx.intro.body"] =
                "多くのカードには効果があり、ラベルがその種類を示します。Snapはプレイしたとき、Lockはロックしたとき、Passiveは条件を満たす間働きます。今回もこのターンのすぐ後に戦闘があります。",

            ["vcard.tutorial.fx.lock.title"] =
                "Ikumiをロック",

            ["vcard.tutorial.fx.lock.body"] =
                "Ikumiをクリックして丸いロックボタンを押します。カードが横向きになり、Lock効果が1回働きます。カードを1枚引き、コインを投げます（Crit）。",

            ["vcard.tutorial.fx.critAsk.title"] =
                "表です！ +1 PLは誰に？",

            ["vcard.tutorial.fx.critAsk.body"] =
                "コインは表なので、Critは成功です。アクティブVTuberのIkumiをクリックしてください。もうすぐ戦闘なので、Power Levelが1つでも大切です。",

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
                "バックステージのJuniperをクリックしてロックを押します。この効果には代償があり、手札を1枚捨てると、代わりに相手のスポット1つにBurnが置かれます。テーブルが順番に聞いてきます。",

            ["vcard.tutorial.fx.discardAsk.title"] =
                "まずは代償：カードを1枚捨てる",

            ["vcard.tutorial.fx.discardAsk.body"] =
                "「捨てる」とは、手札のカードを自分の捨て札に置くことです。Fire Shieldをクリックしてください。サポートはもう2枚使ったので、このターンはどのみち使えません。",

            ["vcard.tutorial.fx.burnAsk.title"] =
                "次はごほうび：Burnを置くスポットは？",

            ["vcard.tutorial.fx.burnAsk.body"] =
                "相手のアクティブスポットをクリックしてください。そこのカードはこのあとあなたのカードと戦います。Burnがあると弱くなります。",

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
                "すべてが数に入る",

            ["vcard.tutorial.fx.combat.body"] =
                "相手がターンを終えると、アクティブVTuberのPower Levelを比べます。Boost、Ally、Burn、属性もすべて含まれます。",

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

            ["vcard.tutorial.puzzle.brief.title"] =
                "最後のターン",

            ["vcard.tutorial.puzzle.brief.body"] =
                "ラウンド最後のターンで、あなたは負けています。相手が先にプレイし、そのあと戦闘までにあなたの1ターンがあります。どのカードもプレイでき指示もないので、勝ち筋を見つけましょう！",

            ["vcard.tutorial.puzzle.brief.next"] =
                "始めよう！",

            ["vcard.tutorial.puzzle.sparring.title"] =
                "まずは相手の番",

            ["vcard.tutorial.puzzle.sparring.body"] =
                "Monarchが進化し、マスコットも加わります。Power Levelが上がるのを見ていましょう。",

            ["vcard.tutorial.puzzle.solve.title"] =
                "8対11：勝ち筋を探そう",

            ["vcard.tutorial.puzzle.solve.body"] =
                "MonarchはPL11です（Power Level 9、マスコットで+1、水は炎に勝つので+1）。あなたのPirate Trickywiは8です。好きな順番でカードをプレイし、上回ったらターンを終え、迷ったらヒントを見ましょう。",

            ["vcard.tutorial.puzzle.solve.hint1"] =
                "属性を見てみましょう。属性は輪になって勝ち合い、Monarchは水です。",

            ["vcard.tutorial.puzzle.solve.hint2"] =
                "水は炎に勝ちますが、電気は水に勝ちます。電気のArielleを、Pirate Trickywiの代わりに戦わせるには？",

            ["vcard.tutorial.puzzle.solve.hint3"] =
                "Arielleをバックステージにプレイし、Hot Swapで入れ替えて+1を彼女に。電気のマスコットElectrobytesが仕上げです。",

            ["vcard.tutorial.puzzle.solved.title"] =
                "見つけました！",

            ["vcard.tutorial.puzzle.solved.body"] =
                "属性の輪はどちら向きにも働きます。Monarchは+1を失い、Arielleは+1を得ました。Hot Swapで正しいVTuberを前に出せば、Pirate Trickywiには無意味だったマスコットも彼女の力になります。",
        };

    private static readonly IReadOnlyDictionary<string, string> SimplifiedChinese =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vcard.tutorial.goal.title"] =
                "战斗前的最后一回合",

            ["vcard.tutorial.goal.body"] =
                "每轮双方各有六个回合，然后舞台上的VTuber进行战斗。胜者得1分，也就是金色发光圆环里的数字，这场短比赛只需要1分。你从最后一个回合加入，每一步都很关键。",

            ["vcard.tutorial.rival.title"] =
                "对手先行动",

            ["vcard.tutorial.rival.body"] =
                "Toma 进化了：Power Level 从8升到9。",

            ["vcard.tutorial.curtain.title"] =
                "轮到你的VTuber了",

            ["vcard.tutorial.curtain.body"] =
                "Monarch 还背面朝上在中间的位置等待。你的第一个回合开始时，她就会登上舞台。",

            ["vcard.tutorial.curtain.next"] =
                "拉开帷幕！",

            ["vcard.tutorial.entrance.title"] =
                "Monarch 登场",

            ["vcard.tutorial.entrance.body"] =
                "你的回合开始：你的VTuber翻到正面。",

            ["vcard.tutorial.powerLevel.title"] =
                "8 对 9",

            ["vcard.tutorial.powerLevel.body"] =
                "圆盘上的数字是 Power Level（PL），战斗中较高者获胜。Monarch 是8，Toma 是9：这样下去你会输。你只剩这一个回合，但你的手牌足以逆转。",

            ["vcard.tutorial.playMascot.title"] =
                "吉祥物：+1",

            ["vcard.tutorial.playMascot.body"] =
                "在手牌中点击 Pestonini，再按卡牌上方发光的圆形图标。同属性的吉祥物给你的VTuber +1 PL。",

            ["vcard.tutorial.evolve.title"] =
                "9 比 9：现在反超",

            ["vcard.tutorial.evolve.body"] =
                "打平了！把 Power Level 9 的 Monarch 打在你的 Monarch 上：较高的形态取代较低的形态。从8进化到9还会抓一张牌。",

            ["vcard.tutorial.worldSpot.title"] =
                "10 比 9：好戏开场",

            ["vcard.tutorial.worldSpot.body"] =
                "你领先了。打出 Shimmering Depths：世界牌由双方共享，会改变整个舞台。",

            ["vcard.tutorial.endTurn.title"] =
                "进入战斗",

            ["vcard.tutorial.endTurn.body"] =
                "按“结束主要阶段”。这是本轮的最后一个回合，所以战斗马上开始。",

            ["vcard.tutorial.combat.title"] =
                "战斗！",

            ["vcard.tutorial.combat.body"] =
                "舞台上的VTuber比较 Power Level。",

            ["vcard.tutorial.point.title"] =
                "你赢了！",

            ["vcard.tutorial.point.body"] =
                "10 胜 9：你得到1分，也赢下了这场短比赛。普通比赛中，战斗后会有一名后台VTuber上前，一直打到3分。第2课将介绍效果与技巧。",

            ["vcard.tutorial.fx.intro.title"] =
                "效果与技巧",

            ["vcard.tutorial.fx.intro.body"] =
                "大多数卡牌都有效果，标签会标明类型：Snap 在打出时生效，Lock 在锁定时生效，Passive 在条件满足期间生效。这次同样在这个回合之后马上战斗。",

            ["vcard.tutorial.fx.lock.title"] =
                "锁定 Ikumi",

            ["vcard.tutorial.fx.lock.body"] =
                "点击 Ikumi 并按圆形的锁定按钮。卡牌横置，它的 Lock 效果生效一次：你抽一张牌，并抛一枚硬币（Crit）。",

            ["vcard.tutorial.fx.critAsk.title"] =
                "正面！谁获得 +1 PL？",

            ["vcard.tutorial.fx.critAsk.body"] =
                "硬币是正面，所以 Crit 成功。点击你的主场VTuber Ikumi：战斗马上开始，每一点 Power Level 都很重要。",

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
                "在后台点击 Juniper 并按锁定。这个效果有代价：你从手牌弃掉一张卡，作为回报，对手的一个位置会被灼烧。牌桌会依次询问你。",

            ["vcard.tutorial.fx.discardAsk.title"] =
                "先付代价：弃一张卡",

            ["vcard.tutorial.fx.discardAsk.body"] =
                "“弃牌”是指把手牌中的一张卡放进自己的弃牌堆。请点击 Fire Shield：你已经打出过两张支援牌，这回合反正也用不了它。",

            ["vcard.tutorial.fx.burnAsk.title"] =
                "再选回报：灼烧哪个位置？",

            ["vcard.tutorial.fx.burnAsk.body"] =
                "点击对手的主场。那里的卡马上要和你的卡战斗，灼烧会让它变弱。",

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
                "现在全都算数",

            ["vcard.tutorial.fx.combat.body"] =
                "对手结束回合后，主场VTuber比较 Power Level。Boost、Ally、Burn 和属性都会计算在内。",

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

            ["vcard.tutorial.puzzle.brief.title"] =
                "最后一回合",

            ["vcard.tutorial.puzzle.brief.body"] =
                "这是本轮的最后一个回合，而你落后了：对手先行动，然后你在战斗前还有一个回合。每张牌都可以打出，没有任何指引——找出制胜之道！",

            ["vcard.tutorial.puzzle.brief.next"] =
                "开始吧！",

            ["vcard.tutorial.puzzle.sparring.title"] =
                "对手先手",

            ["vcard.tutorial.puzzle.sparring.body"] =
                "Monarch 进化了，她的吉祥物也登场了。看看她的 Power Level 如何上升。",

            ["vcard.tutorial.puzzle.solve.title"] =
                "8 对 11：找出制胜之道",

            ["vcard.tutorial.puzzle.solve.body"] =
                "Monarch 有 11 PL：Power Level 9，吉祥物 +1，水克火再 +1。你的 Pirate Trickywi 只有 8。按任意顺序出牌，领先时结束回合，卡住了就看看提示。",

            ["vcard.tutorial.puzzle.solve.hint1"] =
                "看看属性：它们按环相互克制，而 Monarch 是水属性。",

            ["vcard.tutorial.puzzle.solve.hint2"] =
                "水克火，但电克水。Arielle 是电属性——怎样让她代替 Pirate Trickywi 出战？",

            ["vcard.tutorial.puzzle.solve.hint3"] =
                "把 Arielle 打到后台，然后打出 Hot Swap，把 +1 给她。电属性吉祥物 Electrobytes 会完成最后一步。",

            ["vcard.tutorial.puzzle.solved.title"] =
                "你找到了！",

            ["vcard.tutorial.puzzle.solved.body"] =
                "属性环是双向的：Monarch 失去了她的 +1，Arielle 得到了一个。Hot Swap 把对的VTuber送上前台，对 Pirate Trickywi 毫无用处的吉祥物也为她加了分。",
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
