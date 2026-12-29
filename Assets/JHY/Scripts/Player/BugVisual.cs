using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace JHY
{
    /// <summary>고른 캐릭터의 그림을 움직이고, 그 위에 꾸민 그림과 직접 그린 무기를 붙인다. 다른 곤충 프리팹에도 붙일 수 있다.</summary>
    public class BugVisual : NetworkBehaviour
    {
        [Tooltip("좌우로 뒤집히고 회전하는 부모. 꾸민 그림과 무기도 이 아래에 붙는다.")]
        [SerializeField] private Transform root;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private BugHealth health;

        [Header("부활")]
        [Tooltip("하얗게 번쩍일 수 있는 재질.")]
        [SerializeField] private Material flashMaterial;
        [Tooltip("몸 뒤의 보라색 빛.")]
        [SerializeField] private SpriteRenderer aura;

        private const float SilhouetteSeconds = 0.55f;
        // 몸 위에 겹치는 순서. 뿔을 더 올리면 이펙트를 가린다.
        private const int SkinLayer = 1, HornLayer = 15;
        private static readonly Color SafeAura = new Color(0.75f, 0.35f, 1f), GuardAura = new Color(1f, 0.8f, 0.2f);
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        private readonly List<SpriteRenderer> attached = new List<SpriteRenderer>();
        private SpriteRenderer weapon, backWeapon;
        private float flashUntil;
        // 뿔의 크기와 자리. 돌진하면 곱해져서 앞으로 나간다.
        private float hornSize = 1f;
        private Vector2 hornPlace;
        private bool guarded;
        private Material flashInstance, normalMaterial;
        private float appearAt, safeUntil, shineUntil;
        private float squash, squashVelocity, facing = 1f;

        // 움직임을 자연스럽게 하는 값. 모두 그림에만 쓰고 판정에는 영향을 주지 않는다.
        private const float TurnSpeed = 16f, BreathSpeed = 3.6f, BreathSize = 0.025f;
        private const float LeanPerSpeed = 0.7f, MaxLean = 5f;
        private const float StretchPerSpeed = 0.01f, MaxStretch = 0.12f;
        private const float SpinSlow = 380f, SpinFast = 1000f, SpinSeconds = 0.9f;
        private float aimAngle, turn = 1f, lean, stretch, spin, spinSpeed, tumbleAt = -10f;
        private Vector2 lastPosition, velocity;
        private bool tumbling, onGround;
        private float holdUntil;
        private bool posed, concealed;
        private Vector2 poseOffset;
        private float poseTilt;

        // 내 곤충 둘레의 하얀 테두리. 여럿이 뒤엉켜도 내가 어디 있는지 바로 보인다.
        private static readonly Color HaloColor = new Color(1f, 0.98f, 0.88f);
        private SpriteRenderer halo;

        private CharacterInfo character;
        private CharacterSprites sprites;
        // 점프 그림을 재생하기 시작한 시각과 첫 장
        private float clipAt;
        private int clipFrom;
        private bool inAir;
        private float groundTime;

        public override void OnNetworkSpawn()
        {
            MatchManager.Instance.LoadoutChanged += OnLoadoutChanged;
            Rebuild();
        }

        public override void OnNetworkDespawn()
        {
            if (MatchManager.Instance != null) MatchManager.Instance.LoadoutChanged -= OnLoadoutChanged;
            Clear();
        }

        /// <summary>바라보는 방향을 정한다. 그림은 항상 오른쪽을 보고 그려져 있다.</summary>
        public void Look(bool right, float angle)
        {
            if (posed) return;
            facing = right ? 1f : -1f;
            aimAngle = right ? angle : -angle;
        }

        /// <summary>돌진할 때 무기를 앞으로 내미는 정도.</summary>
        public void SetThrust(float scale)
        {
            var size = scale * hornSize;
            var at = hornPlace * scale;
            if (weapon != null)
            {
                weapon.transform.localScale = Vector3.one * size;
                weapon.transform.localPosition = at;
            }
            if (backWeapon == null) return;
            backWeapon.transform.localScale = new Vector3(-size, size, 1f);
            backWeapon.transform.localPosition = new Vector3(-at.x, at.y);
        }

        /// <summary>뛰는 그림을 처음부터 보여 준다.</summary>
        public void PlayJump() => PlayClip(0);

        /// <summary>돌진하는 그림을 보여 준다.</summary>
        public void PlayDash() => PlayClip(character.DashFrame);

        /// <summary>땅에 닿아 있는지. 매 프레임 알려 준다.</summary>
        public void SetGrounded(bool grounded)
        {
            onGround = grounded;
            groundTime = grounded ? groundTime + Time.deltaTime : 0f;
            // 스스로 뛰지 않고 맞아서 떠올랐을 때
            if (!grounded && !inAir) PlayClip(character.DashFrame);
            // 뛰자마자나, 이어서 뛰느라 잠깐 땅에 닿은 동안에는 선 자세로 돌아가지 않는다.
            else if (inAir && groundTime > 0.07f && Time.time > clipAt + 0.15f) inAir = false;
        }

        private void PlayClip(int from)
        {
            clipAt = Time.time;
            clipFrom = from;
            inAir = true;
        }

        private Sprite CurrentSprite()
        {
            if (!inAir || sprites.Jump.Length == 0) return sprites.Idle[(int)(Time.time * character.IdleFps) % sprites.Idle.Length];
            var frame = clipFrom + (int)((Time.time - clipAt) * character.JumpFps);
            var last = sprites.Jump.Length - 1;
            // 날갯짓처럼 되풀이하는 그림이 있으면 공중에 있는 동안 계속 움직인다.
            if (frame > last && character.AirLoopFrom >= 0 && character.AirLoopFrom <= last)
                frame = character.AirLoopFrom + (frame - character.AirLoopFrom) % (sprites.Jump.Length - character.AirLoopFrom);
            return sprites.Jump[Mathf.Min(last, frame)];
        }

        /// <summary>몸을 순간적으로 찌그러뜨린다. 양수는 납작하게, 음수는 길쭉하게.</summary>
        public void Squash(float amount)
        {
            squash = amount;
            squashVelocity = 0f;
        }

        /// <summary>세게 맞아 날아가는 동안 데굴데굴 구른다.</summary>
        /// <param name="launch">날아가는 방향과 세기(초당 유닛).</param>
        public void Tumble(Vector2 launch)
        {
            tumbling = true;
            tumbleAt = Time.time;
            spinSpeed = -Mathf.Sign(launch.x) * Mathf.Lerp(SpinSlow, SpinFast, launch.magnitude / 43f);
        }

        /// <summary>모두 멈추는 연출 동안 지금 자세로 굳는다.</summary>
        /// <param name="launch">맞은 곤충이면 날아갈 쪽(양수가 오른쪽), 아니면 0.</param>
        public void Hold(float seconds, float launch)
        {
            holdUntil = Time.time + seconds;
            tumbleAt += seconds;
            if (launch == 0f) return;
            squash = -0.06f;
            squashVelocity = 0f;
            spin = -Mathf.Sign(launch) * 18f;
        }

        // 속도를 보고 몸을 기울이고 늘린다.
        private void Animate(float dt)
        {
            Vector2 position = transform.position;
            var moved = position - lastPosition;
            lastPosition = position;
            // 부활하거나 판이 바뀌어 순간이동한 것은 움직임으로 치지 않는다.
            var now = moved.magnitude > 8f || Time.deltaTime <= 0f ? Vector2.zero : moved / Time.deltaTime;
            velocity = Vector2.Lerp(velocity, now, 1f - Mathf.Exp(-18f * dt));

            turn = Mathf.MoveTowards(turn, facing, TurnSpeed * dt);
            var smooth = 1f - Mathf.Exp(-12f * dt);
            lean = Mathf.Lerp(lean, Mathf.Clamp(-velocity.x * LeanPerSpeed, -MaxLean, MaxLean), smooth);
            // 빠르게 오르내리면 길쭉해지고, 땅에 서 있으면 숨을 쉰다.
            var wanted = onGround ? 0f : Mathf.Min(MaxStretch, Mathf.Abs(velocity.y) * StretchPerSpeed);
            stretch = Mathf.Lerp(stretch, wanted, smooth);

            if (tumbling)
            {
                spin += spinSpeed * dt;
                spinSpeed *= Mathf.Exp(-1.1f * dt);
                var age = Time.time - tumbleAt;
                if (age > SpinSeconds || onGround && age > 0.12f) tumbling = false;
            }
            else
            {
                // 가까운 쪽으로 돌아서 바로 선다.
                spin = Mathf.LerpAngle(spin, 0f, 1f - Mathf.Exp(-10f * dt));
            }
        }

        /// <summary>지금 자세 그대로 한 가지 색 점무늬 잔상을 남긴다.</summary>
        public void SpawnGhost(Color tint, float seconds)
        {
            if (TestEffects.Instance != null) TestEffects.Instance.Ghost(body, CharacterSprites.GhostOf(body.sprite), tint, seconds);
        }

        /// <summary>몸만 옆으로 살짝 옮긴다. 감전으로 떨릴 때 쓴다.</summary>
        public void Shake(float x) => root.localPosition = new Vector3(poseOffset.x + x, poseOffset.y);

        /// <summary>싸우기 전의 연출에서 몸을 옮기고 보는 쪽을 정한다. 매 프레임 부르며, 실제 위치는 바뀌지 않는다.</summary>
        /// <param name="tilt">앞으로 숙이는 각도.</param>
        public void Pose(Vector2 offset, bool right, float tilt)
        {
            posed = true;
            poseOffset = offset;
            poseTilt = right ? -tilt : tilt;
            facing = right ? 1f : -1f;
            aimAngle = 0f;
            Shake(0f);
        }

        /// <summary>연출이 끝나서 원래대로 돌아온다.</summary>
        public void EndPose()
        {
            if (!posed && !concealed) return;
            posed = false;
            poseOffset = Vector2.zero;
            poseTilt = 0f;
            Shake(0f);
            Conceal(false);
        }

        /// <summary>연출에 나오지 않는 곤충을 잠깐 감춘다.</summary>
        public void Conceal(bool value)
        {
            if (concealed == value) return;
            concealed = value;
            root.gameObject.SetActive(!value);
        }

        public void Flash() => flashUntil = Time.time + 0.13f;

        /// <summary>되살아나기를 기다리는 동안 숨긴다.</summary>
        public void Hide() => root.gameObject.SetActive(false);

        /// <summary>하얀 실루엣으로 나타났다가 원래 색으로 돌아온다. 맞지 않는 동안은 몸이 빛나고 깜빡인다.</summary>
        public void Appear(float safeSeconds)
        {
            root.gameObject.SetActive(true);
            appearAt = Time.time;
            safeUntil = Time.time + safeSeconds;
            if (flashInstance == null) flashInstance = new Material(flashMaterial);
            SetMaterial(flashInstance);
            Squash(-0.45f);
        }

        /// <summary>몸을 잠깐 하얗게 빛낸다.</summary>
        public void Shine(float seconds)
        {
            shineUntil = Time.time + seconds;
            if (flashInstance == null) flashInstance = new Material(flashMaterial);
            if (body.sharedMaterial != flashInstance) SetMaterial(flashInstance);
        }

        /// <summary>공격이 통하지 않는 동안 몸 뒤에 노란 빛을 켠다.</summary>
        public void SetGuarded(bool value) => guarded = value;

        private void SetMaterial(Material material)
        {
            if (normalMaterial == null) normalMaterial = body.sharedMaterial;
            body.sharedMaterial = material;
            foreach (var item in attached) item.sharedMaterial = material;
        }

        // 바꾼 재질과 빛을 시간에 맞춰 되돌린다. 몸의 투명도를 돌려준다.
        private float UpdateAppearance()
        {
            var left = safeUntil - Time.time;
            aura.enabled = left > 0f || guarded;
            if (aura.enabled)
            {
                var glow = left > 0f ? SafeAura : GuardAura;
                glow.a = (0.55f + 0.12f * Mathf.Sin(Time.time * 14f)) * (left > 0f ? Mathf.Clamp01(left * 3f) : 1f);
                aura.color = glow;
            }

            var age = Time.time - appearAt;
            if (flashInstance != null && body.sharedMaterial == flashInstance)
            {
                var white = 1f - Mathf.SmoothStep(0f, 1f, (age - 0.15f) / (SilhouetteSeconds - 0.15f));
                var shining = Time.time < shineUntil;
                flashInstance.SetColor(FlashId, new Color(1f, 0.93f, 1f, shining ? Mathf.Max(white, 0.8f) : white));
                if (age > SilhouetteSeconds && !shining) SetMaterial(normalMaterial);
            }
            return left > 0f && age > SilhouetteSeconds && (int)(Time.time * 12f) % 2 == 0 ? 0.55f : 1f;
        }

        public override void OnDestroy()
        {
            if (flashInstance != null) Destroy(flashInstance);
            base.OnDestroy();
        }

        private void Update()
        {
            // 용수철처럼 출렁이며 원래 모양으로 돌아온다.
            var dt = Mathf.Min(Time.deltaTime, 0.03f);
            var held = Time.time < holdUntil;
            if (!held)
            {
                squashVelocity += (-420f * squash - 18f * squashVelocity) * dt;
                squash += squashVelocity * dt;
                Animate(dt);
            }
            var breath = onGround ? BreathSize * Mathf.Sin(Time.time * BreathSpeed + health.Slot * 1.7f) : 0f;
            var tall = 1f - squash + stretch + breath;
            var wide = 1f + squash - (stretch + breath) * 0.7f;
            // 방향을 바꿀 때 종이처럼 휙 뒤집힌다. 너비가 0이 되면 사라져 보여서 조금 남긴다.
            var side = Mathf.Abs(turn) < 0.2f ? 0.2f * Mathf.Sign(facing) : turn;
            root.localScale = new Vector3(side * wide, tall, 1f);
            root.localRotation = Quaternion.Euler(0f, 0f, aimAngle + lean + spin + poseTilt);

            if (sprites != null && !held) body.sprite = CurrentSprite();
            UpdateHalo();

            var color = Time.time < flashUntil ? new Color(1f, 0.55f, 0.55f) : health.IsAlive ? Color.white : new Color(0.55f, 0.55f, 0.6f, 0.75f);
            color.a *= UpdateAppearance();
            if (body.color == color) return;
            body.color = color;
            foreach (var item in attached) item.color = color;
        }

        private void UpdateHalo()
        {
            var mine = health.IsAlive && health.Slot == MatchManager.Instance.LocalSlot;
            if (halo == null)
            {
                if (!mine) return;
                halo = new GameObject("Halo").AddComponent<SpriteRenderer>();
                halo.transform.SetParent(body.transform, false);
                halo.sortingLayerID = body.sortingLayerID;
                halo.sortingOrder = body.sortingOrder - 1;
            }
            halo.enabled = mine;
            if (!mine) return;
            halo.sprite = CharacterSprites.HaloOf(body.sprite);
            // 은은하게 숨 쉬듯 밝아졌다 어두워진다.
            var color = HaloColor;
            color.a = 0.8f + 0.2f * Mathf.Sin(Time.time * 5f);
            halo.color = color;
        }

        private void OnLoadoutChanged(int slot)
        {
            if (slot == health.Slot) Rebuild();
        }

        private void Rebuild()
        {
            Clear();
            var build = MatchManager.Instance.GetLoadout(health.Slot);
            character = CharacterDatabase.Get(build.Character);
            sprites = CharacterSprites.Get(build.Character, health.Slot);
            body.sprite = CurrentSprite();
            var skin = PartSprites.Skin(build.Skin);
            if (skin != null) Attach("Skin", skin, SkinLayer);

            var stats = BugStats.From(build);
            var horn = stats.BombBranch ? PartSprites.BombBranch : health.Slot == MatchManager.Instance.LocalSlot ? PartSprites.MyHorn(build.Weapon) : PartSprites.Horn(build.Weapon);
            if (horn == null) return;
            weapon = Attach("Weapon", horn, HornLayer);
            if (stats.BackHorn) backWeapon = Attach("BackWeapon", horn, HornLayer);

            // 판정(TestBug.SetUp)과 같은 자리에 같은 크기로 놓는다. 가지 그림은 왼쪽 끝이 기준점이다.
            hornSize = stats.HornSize;
            var place = DrawingShape.HornPlace(build.Character, stats.BombBranch, hornSize);
            hornPlace = new Vector2(place.x, -place.y) * (PartDrawing.WorldSize / PartDrawing.LocalSize);
            SetThrust(1f);
        }

        private SpriteRenderer Attach(string label, Sprite sprite, int order)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(root, false);
            item.sprite = sprite;
            item.sortingLayerID = body.sortingLayerID;
            item.sortingOrder = body.sortingOrder + order;
            item.color = body.color;
            attached.Add(item);
            return item;
        }

        private void Clear()
        {
            weapon = backWeapon = null;
            foreach (var item in attached)
                if (item != null) Destroy(item.gameObject);
            attached.Clear();
        }
    }
}
