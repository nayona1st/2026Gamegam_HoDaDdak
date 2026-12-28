using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace JHY
{
    /// <summary>고른 캐릭터의 그림을 움직이고, 그 위에 장착한 파츠와 직접 그린 무기를 붙인다. 다른 곤충 프리팹에도 붙일 수 있다.</summary>
    public class BugVisual : NetworkBehaviour
    {
        [Tooltip("좌우로 뒤집히고 회전하는 부모. 파츠와 무기도 이 아래에 붙는다.")]
        [SerializeField] private Transform root;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private BugHealth health;

        [Header("부활")]
        [Tooltip("하얗게 번쩍일 수 있는 재질.")]
        [SerializeField] private Material flashMaterial;
        [Tooltip("몸 뒤의 보라색 빛.")]
        [SerializeField] private SpriteRenderer aura;

        private const float SilhouetteSeconds = 0.55f;
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        private readonly List<SpriteRenderer> attached = new List<SpriteRenderer>();
        private SpriteRenderer weapon, backWeapon;
        private float flashUntil;
        private Material flashInstance, normalMaterial;
        private float appearAt, safeUntil;
        private float squash, squashVelocity, facing = 1f;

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
            facing = right ? 1f : -1f;
            root.localRotation = Quaternion.Euler(0f, 0f, right ? angle : -angle);
        }

        /// <summary>돌진할 때 무기를 앞으로 내미는 정도.</summary>
        public void SetThrust(float scale)
        {
            if (weapon != null) weapon.transform.localScale = Vector3.one * scale;
            if (backWeapon != null) backWeapon.transform.localScale = new Vector3(-scale, scale, 1f);
        }

        /// <summary>뛰는 그림을 처음부터 보여 준다.</summary>
        public void PlayJump() => PlayClip(0);

        /// <summary>돌진하는 그림을 보여 준다.</summary>
        public void PlayDash() => PlayClip(character.DashFrame);

        /// <summary>땅에 닿아 있는지. 매 프레임 알려 준다.</summary>
        public void SetGrounded(bool grounded)
        {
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
            return sprites.Jump[Mathf.Min(sprites.Jump.Length - 1, clipFrom + (int)((Time.time - clipAt) * character.JumpFps))];
        }

        /// <summary>몸을 순간적으로 찌그러뜨린다. 양수는 납작하게, 음수는 길쭉하게.</summary>
        public void Squash(float amount)
        {
            squash = amount;
            squashVelocity = 0f;
        }

        /// <summary>지금 모습 그대로 잔상을 남긴다.</summary>
        public void SpawnGhost(Color tint)
        {
            TestEffects.Instance.Ghost(body, tint);
            foreach (var item in attached) TestEffects.Instance.Ghost(item, tint);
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
            aura.enabled = left > 0f;
            if (left > 0f)
            {
                var pulse = 0.55f + 0.12f * Mathf.Sin(Time.time * 14f);
                aura.color = new Color(0.75f, 0.35f, 1f, pulse * Mathf.Clamp01(left * 3f));
            }

            var age = Time.time - appearAt;
            if (flashInstance != null && body.sharedMaterial == flashInstance)
            {
                var white = 1f - Mathf.SmoothStep(0f, 1f, (age - 0.15f) / (SilhouetteSeconds - 0.15f));
                flashInstance.SetColor(FlashId, new Color(1f, 0.93f, 1f, white));
                if (age > SilhouetteSeconds) SetMaterial(normalMaterial);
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
            squashVelocity += (-420f * squash - 18f * squashVelocity) * dt;
            squash += squashVelocity * dt;
            root.localScale = new Vector3(facing * (1f + squash), 1f - squash, 1f);

            if (sprites != null) body.sprite = CurrentSprite();

            var color = Time.time < flashUntil ? new Color(1f, 0.55f, 0.55f) : health.IsAlive ? Color.white : new Color(0.55f, 0.55f, 0.6f, 0.75f);
            color.a *= UpdateAppearance();
            if (body.color == color) return;
            body.color = color;
            foreach (var item in attached) item.color = color;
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
            for (var i = 0; i < build.PartCount; i++)
            {
                var icon = PartSprites.Icon(build.Drawings[i]);
                if (icon == null) continue;
                var item = Attach("Part", icon, 1 + i);
                var center = PartPlacement.Resolve(build, i);
                item.transform.localPosition = new Vector3(center.x, -center.y) * (PartDrawing.WorldSize / PartDrawing.LocalSize);
            }

            var horn = PartSprites.Horn(build.Weapon);
            if (horn == null) return;
            weapon = Attach("Weapon", horn, EffectDatabase.MaxParts + 1);
            if (build.IndexWith(EffectDatabase.Poop) >= 0) backWeapon = Attach("BackWeapon", horn, EffectDatabase.MaxParts + 1);
        }

        private SpriteRenderer Attach(string label, Sprite sprite, int order)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(root, false);
            item.sprite = sprite;
            item.sortingLayerID = body.sortingLayerID;
            item.sortingOrder = body.sortingOrder + order;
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
