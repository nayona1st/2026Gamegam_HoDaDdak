using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 게임의 모든 효과음과 배경음악. Resources/Sounds에 있는 파일을 이름으로 찾아서 내므로,
    /// 같은 이름의 파일로 바꾸면 코드를 고치지 않아도 바뀐 소리가 난다. 파일이 없으면 조용히 넘어간다.
    /// </summary>
    public class GameSound : MonoBehaviour
    {
        private const string Folder = "Sounds";
        private const int Voices = 16;
        // 전체 크기. 배경음악은 효과음을 가리지 않게 작게 튼다.
        private const float EffectVolume = 0.8f, MusicVolume = 0.3f;
        // 판과 판 사이에 배경음악을 줄이는 비율, 곡을 바꾸는 시간과 멎는 시간
        private const float QuietMusic = 0.4f, MusicFade = 0.6f, MusicCut = 0.12f;
        private const string Menu = "Bgm_Menu", Room = "Bgm_Room", Shop = "Bgm_Shop", Battle = "Bgm_Battle", Overtime = "Bgm_Overtime";

        // 소리마다의 크기. 여기에 없으면 0.6이고, EffectVolume을 곱해서 1을 넘지 않게 1.25까지만 쓴다. 싸울 때는 때리고 날아가는 소리가 가장 크고, 특성 소리는 그 뒤에 깔린다.
        private static readonly Dictionary<string, float> Volumes = new Dictionary<string, float>
        {
            { "Hit_Light", 0.7f }, { "Hit_Heavy", 1.1f }, { "Launch", 0.78f }, { "Clash", 0.6f }, { "Dash", 0.35f }, { "Jump", 0.22f }, { "Land", 0.3f }, { "Bounce", 0.58f },
            { "KO_Fall", 1.08f }, { "Finish", 1.2f }, { "Doom", 1.08f },
            { "Count", 0.6f }, { "Go", 0.9f }, { "Overtime", 0.85f }, { "Tick", 0.7f }, { "Drop", 0.55f },
            { "Win", 0.8f }, { "Lose", 0.7f }, { "PointWin", 0.85f }, { "PointLose", 0.85f }, { "FinalWin", 0.95f }, { "FinalLose", 0.8f },
            { "Ui_Click", 0.5f }, { "Ui_Hover", 0.18f }, { "Ui_Open", 0.4f }, { "Ui_Error", 0.3f }, { "Buy", 0.55f }, { "Sell", 0.55f }, { "Restock", 0.6f },
            { "Craft", 0.65f }, { "Attach", 0.5f }, { "Draw", 0.3f }, { "Ready", 0.6f }, { "Join", 0.5f }, { "Emote", 0.4f },
            { "Taunt1", 0.8f }, { "Taunt2", 0.8f }, { "Taunt3", 0.8f }, { "Ally", 0.95f }, { "Revive", 0.45f }, { "Laser_Charge", 0.36f }, { "Laser_Full", 0.33f }, { "Laser_Ready", 0.4f }, { "Laser_Fire", 0.72f }, { "Explosion", 1f },
            { "Spray", 0.18f }, { "Shoot", 0.25f }, { "Fart", 0.25f }, { "Jackpot", 0.4f }, { "Wave", 0.25f }, { "Zap", 0.13f }, { "Coin", 0.4f }, { "Infect", 0.2f }, { "Jam", 0.3f }, { "Dodge", 0.25f },
        };

        private static GameSound instance;

        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> playedAt = new Dictionary<string, float>();
        private readonly AudioSource[] voices = new AudioSource[Voices], music = new AudioSource[2];
        private AudioSource jingle, held;
        private float heldUntil, heldVolume, jingleVolume;
        private int playing;
        private string song;

        // 마우스 아래의 버튼 찾기
        private readonly List<RaycastResult> under = new List<RaycastResult>();
        private PointerEventData pointer;
        private Button hovered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("GameSound", typeof(GameSound)));

        private void Awake()
        {
            instance = this;
            foreach (var clip in Resources.LoadAll<AudioClip>(Folder))
            {
                clips[clip.name] = clip;
                // 싸우다가 처음 낼 때 읽느라 화면이 멈칫하지 않게 미리 읽어 둔다.
                clip.LoadAudioData();
            }
            for (var i = 0; i < voices.Length; i++) voices[i] = NewSource(false);
            for (var i = 0; i < music.Length; i++) music[i] = NewSource(true);
            jingle = NewSource(false);
            held = NewSource(true);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private AudioSource NewSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        // ---------- 효과음 ----------

        /// <summary>자주 나는 소리가 똑같이 들리지 않게 높이를 조금씩 바꾼다.</summary>
        public static float Vary => Random.Range(0.93f, 1.07f);

        /// <param name="name">파일 이름.</param>
        /// <param name="volume">정해 둔 크기에 곱하는 값.</param>
        /// <param name="gap">같은 소리를 이 시간(초) 안에 또 내지 않는다.</param>
        /// <param name="from">파일의 앞을 이만큼(초) 건너뛴다.</param>
        /// <param name="delay">이만큼(초) 기다렸다가 낸다.</param>
        public static void Play(string name, float volume = 1f, float pitch = 1f, float gap = 0.05f, float from = 0f, float delay = 0f)
        {
            if (instance == null || !instance.clips.TryGetValue(name, out var clip)) return;
            var now = Time.unscaledTime;
            if (instance.playedAt.TryGetValue(name, out var last) && now - last < gap) return;
            instance.playedAt[name] = now;

            var source = instance.FreeVoice();
            source.clip = clip;
            source.volume = VolumeOf(name) * volume * GameSettings.Sfx;
            source.pitch = pitch;
            source.time = Mathf.Min(from, clip.length * 0.9f);
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
        }

        // 쉬는 것이 없으면 가장 많이 들려준 것을 끊는다.
        private AudioSource FreeVoice()
        {
            var oldest = voices[0];
            foreach (var source in voices)
            {
                if (!source.isPlaying) return source;
                if (source.time > oldest.time) oldest = source;
            }
            oldest.Stop();
            return oldest;
        }

        private static float VolumeOf(string name) => (Volumes.TryGetValue(name, out var volume) ? volume : 0.6f) * EffectVolume;

        /// <summary>승패처럼 한 번에 하나만 나야 하는 소리. 새로 내면 앞의 것을 끊는다.</summary>
        public static void Jingle(string name)
        {
            if (instance == null || !instance.clips.TryGetValue(name, out var clip)) return;
            instance.jingle.clip = clip;
            instance.jingleVolume = VolumeOf(name);
            instance.jingle.volume = instance.jingleVolume * GameSettings.Sfx;
            instance.jingle.Play();
        }

        /// <summary>부르는 동안 이어지는 소리(그리기, 기 모으기). seconds 안에 다시 부르지 않으면 멎는다.</summary>
        /// <param name="from">처음 날 때 시작할 자리(초).</param>
        public static void Hold(string name, float seconds, float from = 0f)
        {
            if (instance == null || !instance.clips.TryGetValue(name, out var clip)) return;
            instance.heldUntil = Time.unscaledTime + seconds;
            instance.heldVolume = VolumeOf(name) * GameSettings.Sfx;
            var source = instance.held;
            if (source.isPlaying && source.clip == clip) return;
            source.clip = clip;
            source.time = Mathf.Clamp(from, 0f, clip.length * 0.95f);
            source.volume = instance.heldVolume;
            source.Play();
        }

        // ---------- 매 프레임 ----------

        private void Update()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdateMusic(dt);
            if (jingle.isPlaying) jingle.volume = jingleVolume * GameSettings.Sfx;
            if (held.isPlaying)
            {
                held.volume = Mathf.MoveTowards(held.volume, Time.unscaledTime < heldUntil ? heldVolume : 0f, dt * 6f);
                if (held.volume <= 0f) held.Stop();
            }
            UpdateButtons();
        }

        private void UpdateMusic(float dt)
        {
            var wanted = ChooseMusic(out var level);
            if (wanted != song)
            {
                song = wanted;
                if (song != null && clips.TryGetValue(song, out var clip))
                {
                    playing = 1 - playing;
                    music[playing].clip = clip;
                    music[playing].volume = 0f;
                    music[playing].time = 0f;
                    music[playing].Play();
                }
            }
            // 마지막 한 방에 화면이 멎으면 음악도 바로 멎는다.
            var step = dt * MusicVolume / (FinishScene.IsHolding ? MusicCut : MusicFade);
            for (var i = 0; i < music.Length; i++)
            {
                if (!music[i].isPlaying) continue;
                var target = i == playing && song != null ? level * MusicVolume * GameSettings.Bgm : 0f;
                music[i].volume = Mathf.MoveTowards(music[i].volume, target, step);
                if (music[i].volume <= 0f && (i != playing || song == null)) music[i].Stop();
            }
        }

        // 지금 화면에 어울리는 곡. 같은 곡이 이어지면 끊지 않는다.
        private string ChooseMusic(out float level)
        {
            level = 1f;
            var match = MatchManager.Instance;
            if (!TestCamera.AtArena || match == null) return Menu;
            // 다시 이어지기를 기다리는 동안에는 하던 곡을 작게 둔다.
            if (match.IsRecovering)
            {
                level = QuietMusic;
                return song;
            }
            if (!match.IsSpawned || match.LocalSlot < 0 || match.IsPractice) return Room;
            switch (match.Phase)
            {
                case MatchPhase.Build:
                    return Shop;
                case MatchPhase.Countdown:
                    // 정비가 끝나고 처음 싸울 때는 조용히 세고, 이어지는 판에서는 싸우던 곡을 작게 잇는다.
                    level = QuietMusic;
                    return song == Battle || song == Overtime ? Battle : null;
                case MatchPhase.Fight:
                    if (FinishScene.IsHolding) level = 0f;
                    return TestArena.SuddenDeath ? Overtime : Battle;
                case MatchPhase.RoundEnd:
                    level = FinishScene.IsHolding ? 0f : QuietMusic * 0.6f;
                    return song;
                default:
                    return Room;
            }
        }

        // 어느 화면의 버튼이든 올리고 누를 때 소리를 낸다. 싸우는 동안의 클릭은 공격이라 빼 둔다.
        private void UpdateButtons()
        {
            var mouse = Mouse.current;
            var events = EventSystem.current;
            if (mouse == null || events == null || IsFighting() && !PauseMenu.IsOpen)
            {
                hovered = null;
                return;
            }
            if (pointer == null) pointer = new PointerEventData(events);
            pointer.position = mouse.position.ReadValue();
            under.Clear();
            events.RaycastAll(pointer, under);
            var button = under.Count > 0 ? under[0].gameObject.GetComponentInParent<Button>() : null;
            // 창 바깥의 어두운 바닥도 버튼이지만 버튼처럼 보이지 않는다.
            if (button != null && (!button.IsInteractable() || button.transition == Selectable.Transition.None)) button = null;
            if (button != hovered && button != null) Play("Ui_Hover");
            hovered = button;
            if (button != null && mouse.leftButton.wasPressedThisFrame) Play("Ui_Click", 1f, Vary);
        }

        internal static bool IsFighting()
        {
            var match = MatchManager.Instance;
            return TestCamera.AtArena && match != null && match.IsSpawned && !match.IsRecovering && !PracticeRoom.IsOpen && (match.Phase == MatchPhase.Countdown || match.Phase == MatchPhase.Fight || match.Phase == MatchPhase.RoundEnd);
        }
    }
}
