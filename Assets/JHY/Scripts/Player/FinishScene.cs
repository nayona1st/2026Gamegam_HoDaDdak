using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 판을 끝내는 한 방의 연출. 모두 멈춘 채 확대되고, 숲이 어두워지면서 집중선이 뻗고 나뭇잎과 나무 조각이 공중에 멎는다.
    /// 풀리면 곤충과 함께 날아간다. 멈추는 것은 TestArena가 하고, 여기서는 그림만 그린다. TestEffects가 실행 중에 붙인다.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class FinishScene : MonoBehaviour
    {
        /// <summary>멈춰 있는 시간.</summary>
        public const float Seconds = 0.87f;

        private const float ViewSize = 2.7f, Roll = 5f, LeaveSeconds = 0.7f;
        // 집중선: 개수, 안쪽 끝까지의 거리(유닛), 가장 바깥, 다시 그리는 간격
        private const int LineCount = 46, PieceCount = 26;
        private const float LineNear = 2.4f, LineFar = 3.2f, LineEnd = 12.3f, LineFlat = 0.72f, LineThin = 0.02f, RedrawSeconds = 0.1f;
        // 확대했을 때의 화면보다 조금 큰 그림판(유닛)
        private const float CanvasHeight = 8f;
        private const float ShakeSize = 0.03f, ShakeSeconds = 0.6f;
        // 집중선과 별은 곤충(5)보다 뒤, 발판보다 앞에 놓는다.
        private const int LineOrder = 2, PieceOrder = 22;

        private static readonly Color BackDark = new Color(0.34f, 0.46f, 0.4f), GroundDark = new Color(0.4f, 0.5f, 0.42f);
        private static readonly Color32 Cream = new Color32(250, 242, 222, 255), Deep = new Color32(24, 40, 26, 255);
        private static readonly Color32 StarEdge = new Color32(150, 78, 34, 255), StarFace = new Color32(250, 200, 62, 255), StarCore = new Color32(255, 252, 242, 255);

        private struct Piece { public SpriteRenderer Sprite; public Vector2 Way; public float Distance; public int Turn; }

        private readonly Piece[] pieces = new Piece[PieceCount];
        private readonly float[] lineAngle = new float[LineCount], lineStart = new float[LineCount], lineWidth = new float[LineCount];
        private PixelCanvas canvas;
        private SpriteRenderer view;
        private Vector2 center, launch;
        private BugVisual victim;
        private float startAt = -100f, nextDraw;
        private int drawn;
        private bool playing, released;

        /// <summary>모두가 멈춰 있는 동안인지. 이름표처럼 연출을 가리는 것을 숨길 때 본다.</summary>
        public static bool IsHolding { get; private set; }

        /// <param name="at">부딪힌 자리.</param>
        /// <param name="direction">날아갈 방향.</param>
        public void Play(Vector2 at, Vector2 direction, int slot)
        {
            center = at;
            launch = direction.normalized;
            startAt = Time.time;
            nextDraw = 0f;
            playing = IsHolding = true;
            released = false;
            foreach (var bug in TestBug.BySlot)
            {
                if (bug == null || !bug.IsSpawned) continue;
                var visual = bug.GetComponent<BugVisual>();
                visual.Hold(Seconds, bug.Slot == slot ? launch.x : 0f);
                if (bug.Slot == slot) victim = visual;
            }
            for (var i = 0; i < pieces.Length; i++)
            {
                pieces[i].Way = Random.insideUnitCircle.normalized;
                pieces[i].Distance = Random.Range(1.1f, 4.5f);
                pieces[i].Turn = Random.Range(0, 4);
                pieces[i].Sprite.sprite = i % 4 == 0 ? PixelArt.Splinter : PixelArt.Leaves[i % 3];
                pieces[i].Sprite.transform.localScale = Vector3.one * Random.Range(0.8f, 1.2f);
                pieces[i].Sprite.enabled = true;
            }
            if (TestCamera.Instance != null) TestCamera.Instance.Finish(at, Seconds, ViewSize, launch.x < 0f ? -Roll : Roll);
        }

        // 연출이 시작되는 순간 화면이 멈칫하지 않게 미리 만들어 둔다.
        private void Awake()
        {
            var height = (int)(CanvasHeight * PixelCanvas.CellsPerUnit);
            var width = (int)(height * Mathf.Max(16f / 9f, Camera.main.aspect));
            canvas = new PixelCanvas(width, height);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "FinishLines" };
            view = New("FinishLines", LineOrder);
            view.sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.zero, PixelCanvas.CellsPerUnit, 0, SpriteMeshType.FullRect);
            for (var i = 0; i < pieces.Length; i++) pieces[i].Sprite = New("FinishPiece", PieceOrder);
        }

        private SpriteRenderer New(string label, int order)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(transform, false);
            item.sortingOrder = order;
            item.enabled = false;
            return item;
        }

        private void OnDestroy()
        {
            IsHolding = false;
            if (view == null || view.sprite == null) return;
            Destroy(view.sprite.texture);
            Destroy(view.sprite);
        }

        private void LateUpdate()
        {
            if (!playing) return;
            var match = MatchManager.Instance;
            var age = Time.time - startAt;
            var gone = match == null || !match.IsSpawned || match.Phase != MatchPhase.Fight && match.Phase != MatchPhase.RoundEnd;
            if (gone || age > Seconds + LeaveSeconds)
            {
                Stop();
                return;
            }

            IsHolding = age < Seconds;
            if (!IsHolding && !released)
            {
                released = true;
                view.enabled = false;
                if (victim != null) victim.Shake(0f);
                if (TestEffects.Instance != null) TestEffects.Instance.ReleaseFinish(center, launch);
            }
            Tint(IsHolding ? Mathf.Clamp01(age / 0.1f) : 1f - Mathf.Clamp01((age - Seconds) / 0.15f));
            MovePieces(age);
            if (!IsHolding) return;

            if (victim != null) victim.Shake(age > ShakeSeconds ? 0f : (int)(age * 30f) % 2 == 0 ? ShakeSize : -ShakeSize);
            if (Time.time >= nextDraw)
            {
                nextDraw = Time.time + RedrawSeconds;
                Draw();
            }
        }

        private void Stop()
        {
            playing = IsHolding = false;
            view.enabled = false;
            foreach (var piece in pieces) piece.Sprite.enabled = false;
            Tint(0f);
        }

        private static void Tint(float dark)
        {
            if (TestCamera.Instance != null) TestCamera.Instance.Background.color = Color.Lerp(Color.white, BackDark, dark);
            if (TestArena.Instance != null) TestArena.Instance.Tint(Color.Lerp(Color.white, GroundDark, dark));
        }

        // 맞은 자리에서 튀어나와 거의 멎었다가, 풀리면 곤충이 날아가는 쪽으로 쓸려 간다.
        private void MovePieces(float age)
        {
            var burst = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.23f), 3f);
            var after = Mathf.Max(0f, age - Seconds);
            foreach (var piece in pieces)
            {
                var distance = piece.Distance * (0.35f + 0.65f * burst) + Mathf.Min(age, Seconds) * 0.3f;
                var at = center + new Vector2(piece.Way.x, piece.Way.y * 0.62f) * (distance + after * 5f) + launch * (after * (8f + piece.Distance * 6f) + after * after * 40f);
                piece.Sprite.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, 90f * (piece.Turn + (int)(age / (after > 0f ? 0.07f : 0.3f)))));
            }
        }

        // ---------- 집중선과 별 ----------

        private void Draw()
        {
            var step = Mathf.PI * 2f / LineCount;
            for (var i = 0; i < LineCount; i++)
            {
                lineAngle[i] = Random.Range(-0.05f, 0.05f);
                lineStart[i] = Random.Range(LineNear, LineFar);
                lineWidth[i] = Random.Range(0.012f, 0.032f);
            }
            canvas.Clear();
            canvas.CenterOn(TestCamera.Instance != null ? (Vector2)TestCamera.Instance.transform.position : center);
            var middle = canvas.ToCell(center, 1);
            for (var y = 0; y < canvas.Height; y++)
                for (var x = 0; x < canvas.Width; x++)
                {
                    float dx = (x + 0.5f - middle.x) / PixelCanvas.CellsPerUnit, dy = (y + 0.5f - middle.y) / PixelCanvas.CellsPerUnit;
                    // 가운데는 비워 두므로 먼저 거른다. 눌린 원 모양이라 위아래가 더 가깝다.
                    var flat = dx * dx + dy * dy / (LineFlat * LineFlat);
                    if (flat < LineNear * LineNear) continue;
                    var angle = Mathf.Atan2(dy, dx);
                    var i = Mathf.RoundToInt(angle / step);
                    var off = Mathf.Abs(angle - i * step - lineAngle[(i + LineCount) % LineCount]);
                    i = (i + LineCount) % LineCount;
                    var start = lineStart[i];
                    flat = Mathf.Sqrt(flat);
                    // 안쪽 끝이 점점이 끊기지 않게 한 칸은 이어서 그린다.
                    if (flat < start || off * flat > Mathf.Max(LineThin, lineWidth[i] * LineEnd * (flat - start) / (LineEnd - start))) continue;
                    canvas.Dot(x, y, 1, i % 3 == 0 ? Deep : Cream);
                }

            var big = drawn++ % 2 == 0 ? 0f : 4f;
            canvas.Star(center, 41f + big, 13f, 7, 0.2f, 1, StarEdge);
            canvas.Star(center, 35f + big, 11f, 7, 0.2f, 1, StarFace);
            canvas.Star(center, 22f, 8f, 7, 0.2f, 1, StarCore);
            view.transform.position = canvas.Origin;
            view.sprite.texture.SetPixels32(canvas.Pixels);
            view.sprite.texture.Apply(false);
            view.enabled = true;
        }
    }
}
