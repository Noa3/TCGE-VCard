// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Profile and table musical bed. Deliberately cannot inspect cards, choices, scores or private state.</summary>
/// <remarks>A stage table plays its own music instead of a looped file; this class passes it a level and an event, nothing else.</remarks>
public partial class MatchSoundscape : Node
{
    private sealed class Deck
    {
        public readonly AudioStreamPlayer Music=new(){Bus="Master",MaxPolyphony=1};
        public readonly AudioStreamPlayer Ambience=new(){Bus="Master",MaxPolyphony=1};
        public string? Bank;
        public float Gain;
    }
    private readonly Deck[] _decks={new(),new()};
    private readonly HashSet<string> _missing=new(StringComparer.Ordinal);
    private string _bank="neutral", _profileBank="neutral", _tableBank="";
    private bool _active,_suppressed,_muted,_ready;
    private float _music=.45f,_ambience=.5f,_duck=1,_duckTarget=1;
    public const int VoiceLimit=4;
    private VCardPartyMusic? _party;
    private bool _partyGiven;
    /// <summary>The VCard music while it is this table's; null on every other table.</summary>
    public VCardPartyMusic? Party=>_party;
    /// <summary>The beat of the running music; a tempo of 0 while no table with a beat is shown.</summary>
    public StageBeat Beat=>_party?.Beat??default;
    public int ActiveCount=>_decks.Sum(d=>(d.Music.Playing?1:0)+(d.Ambience.Playing?1:0))
        +(_party?.ActiveCount??0)
        ;
    public int TotalStarted {get;private set;}
    public string Bank=>_bank;
    public float MenuGain=>_duck;
    public IReadOnlyList<float> BlendGains=>_decks.Select(d=>d.Gain).ToArray();

    public override void _Ready()
    {
        for(var i=0;i<_decks.Length;i++)
        {
            _decks[i].Music.Name="Music"+i;_decks[i].Ambience.Name="Ambience"+i;
            AddChild(_decks[i].Music);AddChild(_decks[i].Ambience);
        }
        _ready=true;Reconcile();
    }
    public void SetProfile(MatchPresentationProfile profile)
    {
        _profileBank=profile.SoundscapeBank; SelectBank();
    }
    public void SetTableBank(string bank)
    {
        _tableBank=bank; SelectBank();
    }
    private void SelectBank()
    {
        // The felt table's theme has no say on a stage: its lights follow its own music.
        var bank=string.IsNullOrEmpty(_tableBank)||_profileBank==VCardPartyMusic.Bank ? _profileBank : _tableBank;
        if(_bank==bank)return;
        _bank=bank;Reconcile();
    }
    /// <summary>How far the VCard match has come, and what just happened. <paramref name="baseline"/>: nothing before this counts.</summary>
    public void GiveParty(PartyMoment moment,bool baseline)
    {
        if(_suppressed||!_ready||_profileBank!=VCardPartyMusic.Bank){RetireParty();return;}
        if(_party is null){_party=new VCardPartyMusic{Name="Party"};AddChild(_party);baseline=true;}
        _partyGiven=true;_party.Give(moment,baseline);UpdateParty();
    }
    /// <summary>Gives the running music to another owner.</summary>
    internal VCardPartyMusic? HandOverParty(Node owner)
    {
        var party=_party;_party=null;_partyGiven=false;party?.MoveTo(owner);return party;
    }
    private void RetireParty()
    {
        if(_party is null)return;
        var party=_party;_party=null;_partyGiven=false;RemoveChild(party);party.QueueFree();
    }
    private void UpdateParty()
    {
        if(_party is null)return;
        if(_suppressed||_bank!=VCardPartyMusic.Bank){RetireParty();return;}
        if(!IsProcessing())_duck=_duckTarget;
        _party.SetVolume(_partyGiven&&!_muted?_duck*_music*MusicLevel:0);
    }
    private const float MusicLevel=.25f;
    /// <summary>The volume of a table's own music outside a match screen, by the same settings.</summary>
    internal static float PartyVolume(ClientPreferences preferences)=>
        preferences.Muted||!float.IsFinite(preferences.Volume)||preferences.Volume<=0?0:Level(preferences.MusicVolume,.45f)*MusicLevel;
    public void SetActive(bool active){_active=active;Reconcile();}
    public void Suppress(){_suppressed=true;Reconcile();}
    private bool _menuOpen,_spoken;
    public void SetMenuOpen(bool open){_menuOpen=open;Duck();}
    /// <summary>Somebody speaks (a lesson is read aloud): the music steps back under the words.</summary>
    public void SetVoiceOver(bool speaks){_spoken=speaks;Duck();}
    private void Duck(){_duckTarget=_menuOpen?.55f:_spoken?.5f:1;Reconcile();}
    public void SetPreferences(ClientPreferences preferences)
    {
        _music=Level(preferences.MusicVolume,.45f);_ambience=Level(preferences.AmbienceVolume,.5f);
        _muted=preferences.Muted || !float.IsFinite(preferences.Volume) || preferences.Volume<=0;
        // Zero/mute must not wait for a fade to silence the mixer.
        if(_ready)foreach(var deck in _decks){if(_music<=0)deck.Music.Stop();if(_ambience<=0)deck.Ambience.Stop();}
        Reconcile();
    }
    private static float Level(float value,float fallback)=>float.IsFinite(value)?Math.Clamp(value,0,1):fallback;
    private bool Audible=>_active&&!_suppressed&&!_muted&&(_music>0||_ambience>0);
    private void Reconcile()
    {
        if(!_ready)return;
        if(!Audible)
        {
            foreach(var deck in _decks){deck.Music.Stop();deck.Ambience.Stop();deck.Gain=0;}
            SetProcess(false);UpdateParty();return;
        }
        EnsureDesired();SetProcess(true);UpdateParty();
    }
    private void EnsureDesired()
    {
        if(_decks.Any(d=>d.Bank==_bank))return;
        var slot=_decks.FirstOrDefault(d=>d.Gain==0);
        if(slot is null)return; // Latest request only; fade both old banks before replacing a live voice.
        Release(slot);slot.Bank=_bank;
        slot.Music.Stream=Load(_bank,"music");slot.Ambience.Stream=Load(_bank,"ambience");
    }
    private AudioStreamWav? Load(string bank,string kind)
    {
        // Its music is the party's, not one looped file, and there is no hall under it: people are only heard when something happens.
        if(bank==VCardPartyMusic.Bank)return null;
        // A profile is trusted code, but do not allow accidental path traversal from a future provider.
        var key=bank+"/"+kind;
        if(_missing.Contains(key))return null;
        var path=$"res://Assets/Audio/Soundscape/{bank}/{kind}.wav";
        if(string.IsNullOrEmpty(bank)||!bank.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')||!ResourceLoader.Exists(path))
        {_missing.Add(key);GD.PushWarning("Missing soundscape bank/channel: "+key);return null;}
        var stream=ResourceLoader.Load<AudioStreamWav>(path,cacheMode:ResourceLoader.CacheMode.Ignore);
        if(stream is null){_missing.Add(key);GD.PushWarning("Invalid soundscape channel: "+key);return null;}
        stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;stream.LoopBegin=0;
        stream.LoopEnd=(int)Math.Round(stream.GetLength()*stream.MixRate);
        return stream;
    }
    public override void _Process(double delta)
    {
        var step=(float)Math.Clamp(delta,0,.1);
        _duck=Mathf.MoveToward(_duck,_duckTarget,step*1.5f);
        foreach(var deck in _decks)
        {
            deck.Gain=Mathf.MoveToward(deck.Gain,deck.Bank==_bank?1:0,step/.9f);
            Play(deck.Music,deck.Gain*_duck*_music*MusicLevel);
            Play(deck.Ambience,deck.Gain*_duck*_ambience*.12f);
            if(deck.Gain==0&&deck.Bank!=_bank)Release(deck);
        }
        EnsureDesired();UpdateParty();
        // Stable looping is handled by the audio mixer; no per-frame scene work is needed.
        if(_duck==_duckTarget && _decks.Any(d=>d.Bank==_bank&&d.Gain==1) && _decks.All(d=>d.Bank==_bank||d.Bank is null))SetProcess(false);
    }
    private void Play(AudioStreamPlayer player,float gain)
    {
        if(gain<=0||player.Stream is null){player.Stop();return;}
        player.VolumeDb=Mathf.LinearToDb(Math.Max(.00001f,gain));
        if(!player.Playing){player.Play();TotalStarted++;}
    }
    private static void Release(Deck deck)
    {
        foreach(var player in new[]{deck.Music,deck.Ambience})
        {player.Stop();var stream=player.Stream;player.Stream=null;stream?.Dispose();}
        deck.Bank=null;deck.Gain=0;
    }
    public override void _ExitTree(){foreach(var deck in _decks)Release(deck);_ready=false;}
}
