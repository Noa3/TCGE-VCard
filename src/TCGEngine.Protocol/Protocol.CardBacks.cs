// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// The fixed shape of a card back on the wire: 240 × 336 RGB8, and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fixed, and the size is a constant rather than a header field.</b> A client uploads one
/// cosmetic image and every other client downloads it. If the dimensions travelled in the message,
/// a client could say "8192 × 8192" and the receiver would allocate 200 MB for a picture of a card
/// back - so the shape is fixed here and both sides derive it rather than being told.
/// </para>
/// <para>
/// <b>Why 240 × 336 and not the 480 × 672 the source file recommends.</b> The source image is
/// uploaded once and kept at full size; what travels is this reduced form. A card back on a table is
/// about 60 pixels wide, so 240 is already four times what a player sees, and 336 keeps the 5:7
/// ratio the art direction asks for - a back that is not 5:7 reads as a stretched back even when
/// nobody can say why.
/// </para>
/// <para>
/// <b>No image decoder anywhere.</b> These are bytes, not a PNG. The server hashes them and passes
/// them on; a decoder is a parser, and a parser on the server is a way in. The client decodes its
/// own file, converts it, and uploads pixels.
/// </para>
/// </remarks>
public static class CardBackPixels
{
    /// <summary>Width in pixels.</summary>
    public const int Width = 240;

    /// <summary>Height in pixels.</summary>
    public const int Height = 336;

    /// <summary>Bytes per pixel: red, green, blue, no alpha.</summary>
    public const int BytesPerPixel = 3;

    /// <summary>The exact number of bytes one card back is.</summary>
    public const int ByteCount = Width * Height * BytesPerPixel;

    /// <summary>The JSON base64 byte count of one canonical RGB payload.</summary>
    public const int EncodedByteCount = ((ByteCount + 2) / 3) * 4;

    /// <summary>The maximum UTF-8 message sent by the server and accepted by a client.</summary>
    /// <remarks>
    /// Six backs cover the largest supported table. JSON encodes byte arrays as base64;
    /// the remaining budget covers hashes, player IDs and the message envelope.
    /// </remarks>
    public const int MaxServerMessageBytes = (EncodedByteCount * 6) + 8192;

    /// <summary>The maximum UTF-8 message sent by a client and accepted by the server.</summary>
    /// <remarks>One base64-encoded back, plus the lobby, session and request envelope.</remarks>
    public const int MaxClientMessageBytes = EncodedByteCount + 4096;

    /// <summary>
    /// The hash a card back is identified by, so an unchanged upload is not sent again.
    /// </summary>
    /// <remarks>
    /// <b>SHA-256 over the pixels, not over a file name or a timestamp.</b> The client wants to know
    /// whether its picture changed, and a name or a timestamp answers a different question: rename
    /// the file and the server would reload 200 KB for a picture that is identical. The hash is
    /// what makes "unchanged" mean unchanged.
    /// </remarks>
    public static string Hash(byte[] rgb) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgb)).ToLowerInvariant();

    /// <summary>
    /// Whether these bytes are a card back this protocol accepts.
    /// </summary>
    /// <remarks>
    /// The length and nothing else. Every byte value is a valid RGB value, so there is no second
    /// thing to check, and a method that checked more would only give the impression of a stronger
    /// guarantee than "the right number of bytes" actually is.
    /// </remarks>
    public static bool IsValid(byte[]? rgb) => rgb is not null && rgb.Length == ByteCount;

    /// <summary>The same check on a view that already carries its bytes.</summary>
    public static bool IsValid(CardBackView view) => IsValid(view.Rgb);
}
/// <summary>
/// One player's card back, as the table sees it.
/// </summary>
/// <remarks>
/// <b>The pixels are public and the hash is what makes them stable.</b> A record rather than a class
/// because it crosses a message boundary and is compared by value on the client - the client keeps
/// the old object when the hash is unchanged, which is what stops a 200 KB texture being reloaded
/// every time the server re-sends the table.
/// </remarks>
public sealed record CardBackView(PlayerId Player, string Hash, byte[] Rgb);

/// <summary>
/// A player asks for the table's card backs.
/// </summary>
/// <remarks>
/// Names only the lobby. It cannot name a player, which is the point: a client that could ask for
/// one specific player's back could use the request to learn who is in a room it is not seated in.
/// </remarks>
public sealed record RequestCardBacksMessage : ClientMessage
{
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

/// <summary>
/// A player offers their own card back to the room.
/// </summary>
/// <remarks>
/// <para>
/// <b>Pixels only, no player field.</b> The server takes the sender from the connection, so a
/// client cannot set a back for somebody else. That is why this message has no "Player": the field
/// would be a claim, and a claim the server does not have to believe is not a field.
/// </para>
/// <para>
/// <b>One per seat, and the last one wins.</b> A player may change their back at any time in a room;
/// there is no history, because the table shows the current one and nothing else.
/// </para>
/// </remarks>
public sealed record SetCardBackMessage : ClientMessage
{
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;

    /// <summary>Canonical pixels, or an explicit null to restore the default back.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    public byte[]? Rgb { get; init; } = Array.Empty<byte>();
}

/// <summary>
/// Every card back currently in a room, for everyone in it.
/// </summary>
/// <remarks>
/// Sent on request and whenever one changes, so a client that joins late or reconnects gets the
/// current state rather than waiting for the next change. The list can be empty - a room where
/// nobody chose a back is a normal room, not a room with nothing to say.
/// </remarks>
public sealed record CardBacksMessage : ServerMessage
{
    public string LobbyId { get; init; } = string.Empty;

    public IReadOnlyList<CardBackView> Backs { get; init; } = Array.Empty<CardBackView>();
}
