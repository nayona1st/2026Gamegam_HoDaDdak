using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_STANDALONE_WIN
using System.Runtime.InteropServices;
using System.Threading;
#endif

namespace JHY
{
    /// <summary>
    /// '줴줴이야'로 이겼을 때 모두에게 보여 줄 사진. 이 컴퓨터에 한 장만 저장해 두고, 방에 들어갈 때 방장에게 보낸다.
    /// 인터넷으로 보내야 하므로 고를 때 작게 줄여서 저장한다.
    /// </summary>
    public static class TauntPhoto
    {
        /// <summary>보낼 수 있는 가장 큰 크기. 이보다 크면 한 번에 보낼 수 없다.</summary>
        public const int MaxBytes = 45 * 1024;
        private const long MaxFileBytes = 40L * 1024 * 1024;

        // 긴 쪽의 길이. 앞에서부터 줄여 보고, 처음으로 MaxBytes 안에 들어오는 것을 쓴다.
        private static readonly int[] Sizes = { 384, 320, 256, 192, 128 };

        private static byte[] data;
        private static Sprite preview;

        private static string FilePath => Path.Combine(Application.persistentDataPath, "TauntPhoto.dat");

        /// <summary>저장해 둔 사진. 없으면 빈 배열.</summary>
        public static byte[] Data
        {
            get
            {
                if (data != null) return data;
                data = Array.Empty<byte>();
                try
                {
                    if (File.Exists(FilePath)) data = File.ReadAllBytes(FilePath);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning($"[Photo] 저장된 사진을 읽지 못했습니다: {e.Message}");
                }
                if (data.Length > MaxBytes) data = Array.Empty<byte>();
                return data;
            }
        }

        public static bool Has => Data.Length > 0;

        /// <summary>사진 고르는 창이 떠 있는지.</summary>
        public static bool IsChoosing { get; private set; }

        /// <summary>사진 창에 보여 줄 작은 그림. 사진이 없으면 null.</summary>
        public static Sprite Preview => preview != null ? preview : preview = ToSprite(Data);

        /// <summary>
        /// 창을 띄워 사진을 고르고 저장한다. 창이 떠 있는 동안에도 게임은 계속 돌아간다.
        /// problem은 실패한 까닭이고, 그냥 취소했으면 빈 글자다.
        /// </summary>
        public static async Task<(bool changed, string problem)> ChooseAsync()
        {
            if (IsChoosing) return (false, "");
            IsChoosing = true;
            try
            {
                var path = await PickFileAsync();
                return string.IsNullOrEmpty(path) ? (false, "") : (Load(path, out var problem), problem);
            }
            finally
            {
                IsChoosing = false;
            }
        }

        private static bool Load(string path, out string problem)
        {
            problem = "";
            try
            {
                if (new FileInfo(path).Length > MaxFileBytes)
                {
                    problem = "사진 파일이 너무 큽니다 (40MB까지)";
                    return false;
                }
                var made = Shrink(File.ReadAllBytes(path));
                if (made == null)
                {
                    problem = "이 파일은 쓸 수 없습니다. PNG나 JPG 사진을 골라 주세요";
                    return false;
                }
                File.WriteAllBytes(FilePath, made);
                SetData(made);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problem = "사진을 읽거나 저장하지 못했습니다";
                Debug.LogWarning($"[Photo] {e.Message}");
                return false;
            }
        }

        private static void SetData(byte[] value)
        {
            data = value;
            Release(preview);
            preview = null;
        }

        /// <summary>받은 사진을 그림으로 바꾼다. 읽을 수 없으면 null. 다 쓰면 Release로 지운다.</summary>
        public static Sprite ToSprite(byte[] photo)
        {
            if (photo == null || photo.Length == 0) return null;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TauntPhoto" };
            if (!texture.LoadImage(photo, true))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        public static void Release(Sprite sprite)
        {
            if (sprite == null) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        // ---------- 줄이기 ----------

        private static byte[] Shrink(byte[] file)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                // 못 읽는 형식이면 false가 되거나 8x8짜리 물음표 그림이 된다.
                if (!source.LoadImage(file) || source.width <= 8 && source.height <= 8) return null;
                var turns = PhoneTurns(file);
                foreach (var size in Sizes)
                {
                    var small = Turn(Resize(source, size), turns);
                    // 배경이 투명한 그림은 그대로 투명하게 둔다.
                    var made = HasHoles(small) ? small.EncodeToPNG() : small.EncodeToJPG(80);
                    UnityEngine.Object.Destroy(small);
                    if (made.Length <= MaxBytes) return made;
                }
                return null;
            }
            finally
            {
                UnityEngine.Object.Destroy(source);
            }
        }

        // 휴대폰 사진은 눕혀 저장하고 '돌려서 보라'는 표시만 남긴다. 시계 방향으로 90도씩 몇 번 돌려야 하는지 읽는다.
        internal static int PhoneTurns(byte[] file)
        {
            if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8) return 0;
            for (var at = 2; at + 4 < file.Length && file[at] == 0xFF;)
            {
                var length = file[at + 2] << 8 | file[at + 3];
                if (file[at + 1] == 0xE1 && at + 18 < file.Length && file[at + 4] == 'E' && file[at + 5] == 'x' && file[at + 6] == 'i' && file[at + 7] == 'f')
                {
                    var start = at + 10;
                    var little = file[start] == 'I';
                    int Two(int i) => i + 1 >= file.Length ? 0 : little ? file[i] | file[i + 1] << 8 : file[i] << 8 | file[i + 1];
                    int Four(int i) => little ? Two(i) | Two(i + 2) << 16 : Two(i) << 16 | Two(i + 2);
                    var list = start + Four(start + 4);
                    if (list < start || list >= file.Length) return 0;
                    for (int i = 0, count = Two(list); i < count; i++)
                    {
                        var entry = list + 2 + i * 12;
                        if (Two(entry) != 0x112) continue;
                        var way = Two(entry + 8);
                        return way == 6 ? 1 : way == 3 ? 2 : way == 8 ? 3 : 0;
                    }
                    return 0;
                }
                // 여기부터는 그림 내용이라 더 볼 것이 없다.
                if (file[at + 1] == 0xDA) return 0;
                at += 2 + length;
            }
            return 0;
        }

        private static Texture2D Turn(Texture2D texture, int turns)
        {
            for (; turns > 0; turns--)
            {
                int w = texture.width, h = texture.height;
                Color32[] from = texture.GetPixels32(), to = new Color32[from.Length];
                // 시계 방향으로 한 번. 배열은 아래 줄부터 들어 있다.
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++) to[(w - 1 - x) * h + y] = from[y * w + x];
                UnityEngine.Object.Destroy(texture);
                texture = new Texture2D(h, w, TextureFormat.RGBA32, false);
                texture.SetPixels32(to);
                texture.Apply(false);
            }
            return texture;
        }

        private static Texture2D Resize(Texture source, int longest)
        {
            var scale = Mathf.Min(1f, (float)longest / Mathf.Max(source.width, source.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale)), height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));

            // 한 번에 많이 줄이면 자글자글해지므로 절반씩 줄여 나간다.
            int w = source.width, h = source.height;
            var from = source;
            RenderTexture held = null;
            while (w > width * 2 || h > height * 2)
            {
                w = Mathf.Max(width, w / 2);
                h = Mathf.Max(height, h / 2);
                from = held = Copy(from, held, w, h);
            }
            held = Copy(from, held, width, height);

            var before = RenderTexture.active;
            RenderTexture.active = held;
            var made = new Texture2D(width, height, TextureFormat.RGBA32, false);
            made.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            made.Apply(false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(held);
            return made;
        }

        private static RenderTexture Copy(Texture from, RenderTexture old, int width, int height)
        {
            var to = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            from.filterMode = FilterMode.Bilinear;
            Graphics.Blit(from, to);
            if (old != null) RenderTexture.ReleaseTemporary(old);
            return to;
        }

        private static bool HasHoles(Texture2D texture)
        {
            foreach (var pixel in texture.GetPixels32())
                if (pixel.a < 250) return true;
            return false;
        }

        // ---------- 파일 고르는 창 ----------

#if UNITY_STANDALONE_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class OpenFileName
        {
            public int StructSize;
            public IntPtr Owner, Instance;
            public string Filter, CustomFilter;
            public int MaxCustomFilter, FilterIndex;
            public string File;
            public int MaxFile;
            public string FileTitle;
            public int MaxFileTitle;
            public string InitialDirectory, Title;
            public int Flags;
            public short FileOffset, FileExtension;
            public string DefaultExtension;
            public IntPtr CustomData, Hook;
            public string TemplateName;
            public IntPtr Reserved;
            public int ReservedNumber, FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
        private static extern bool GetOpenFileName([In, Out] OpenFileName data);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        // 창을 게임과 같은 줄기에서 띄우면 고르는 동안 게임이 멈춰서, 방장이면 모두가 멈추고 연결이 끊길 수 있다.
        private static Task<string> PickFileAsync()
        {
            var picked = new TaskCompletionSource<string>();
            var owner = GetActiveWindow();
            var thread = new Thread(() =>
            {
                try
                {
                    picked.TrySetResult(PickFile(owner));
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    picked.TrySetResult(null);
                }
            }) { IsBackground = true };
            thread.TrySetApartmentState(ApartmentState.STA);
            thread.Start();
            return picked.Task;
        }

        private static string PickFile(IntPtr owner)
        {
            // 탐색기 모양, 있는 파일만, 실행 폴더를 바꾸지 않음
            const int explorer = 0x80000, fileMustExist = 0x1000, pathMustExist = 0x800, keepDirectory = 0x8;
            const int longest = 2048;
            var window = new OpenFileName
            {
                Owner = owner, Filter = "사진 (PNG, JPG)\0*.png;*.jpg;*.jpeg\0\0", File = new string('\0', longest), MaxFile = longest,
                FileTitle = new string('\0', 256), MaxFileTitle = 256, Title = "줴줴이야 사진 고르기", Flags = explorer | fileMustExist | pathMustExist | keepDirectory,
            };
            window.StructSize = Marshal.SizeOf(window);
            return GetOpenFileName(window) ? window.File : null;
        }
#else
        private static Task<string> PickFileAsync() => Task.FromResult<string>(null);
#endif
    }
}
