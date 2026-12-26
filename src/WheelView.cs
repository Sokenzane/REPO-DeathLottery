using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static DeathLottery.Lang;

namespace DeathLottery
{
    internal sealed class WheelView : IDisposable
    {
        readonly List<Object> owned = new List<Object>();
        readonly List<Image> emblems = new List<Image>();
        readonly Sprite[] atlas = new Sprite[Rules.Defaults.Length];
        readonly RectTransform root, wheel, rotor, pointer, panel;
        readonly Image lamps, resultBadge, glow, hub, frame;
        readonly CanvasGroup dialGroup;
        readonly Sprite bulbsA, bulbsB;
        readonly Sprite[] hubs, cards;
        readonly Disc disc;
        readonly TMP_FontAsset font;
        readonly TextMeshProUGUI title, prompt, heading, detail, countdown, owner;
        readonly Music music;
        int previousSerial = -1, crossed;
        bool sung;
        Phase previous;
        float flick;

        static RectTransform Box(Transform parent, string name, float width, float height, float x = 0, float y = 0)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent) rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        static Image Picture(Transform parent, Sprite sprite, float size, float x = 0, float y = 0)
        {
            var img = Box(parent, sprite.name, size, size, x, y).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        Texture2D Load(string name)
        {
            using var stream = typeof(WheelView).Assembly.GetManifestResourceStream("DeathLottery." + name + ".png");
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            owned.Add(tex);
            if (!tex.LoadImage(bytes.ToArray(), true)) throw new IOException(name);
            tex.name = name;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        Sprite SpriteOf(Texture2D tex, Rect rect, int border = 0)
        {
            var s = Sprite.Create(tex, rect, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            s.name = tex.name;
            owned.Add(s);
            return s;
        }

        Sprite Art(string name, int border = 0)
        {
            var t = Load(name);
            return SpriteOf(t, new Rect(0, 0, t.width, t.height), border);
        }

        static TMP_FontAsset GameFont()
        {
            const string sample = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789éèêàâçîôùÉÈÊÀÂÇÎÔÙ$'!?%[]";
            // The game's own display font, the one on its health and item texts.
            foreach (var ui in new SemiUI[] { ItemInfoUI.instance, HealthUI.instance })
            {
                var own = ui ? ui.GetComponent<TextMeshProUGUI>() : null;
                if (own && own.font && own.font.HasCharacters(sample, out uint[] _, true, true)) return own.font;
            }
            var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            var latin = fonts.FirstOrDefault(f => f && f.name == "LiberationSans SDF");
            if (latin && latin.HasCharacters(sample, out uint[] _, false, false)) return latin;
            var preferred = TMP_Settings.defaultFontAsset;
            if (preferred && preferred.HasCharacters(sample)) return preferred;
            return fonts.FirstOrDefault(f => f && f.HasCharacters(sample)) ??
                fonts.FirstOrDefault(f => f && f.HasCharacters(sample, out uint[] _, true, true)) ?? preferred;
        }

        TextMeshProUGUI Label(Transform parent, float y, float width, float height, int color, float max, float x = 0)
        {
            var text = Box(parent, "Lettering", width, height, x, y).gameObject.AddComponent<TextMeshProUGUI>();
            if (font) text.font = font;
            text.raycastTarget = false;
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMax = max;
            text.fontSizeMin = 14;
            text.color = Disc.Ink(color);
            text.outlineColor = new Color32(17, 7, 24, 255);
            text.outlineWidth = .21f;
            return text;
        }

        /// <summary>A line of help on the scene: warm white, thin black edge, keys in yellow.</summary>
        static void Discreet(TextMeshProUGUI text)
        {
            text.richText = true;
            text.color = new Color32(241, 238, 228, 255);
            text.outlineColor = new Color32(0, 0, 0, 255);
            text.outlineWidth = .16f;
        }

        // Player names can hold anything: keep them from being read as formatting.
        static string Plain(string name) => (name ?? "").Replace('<', '(').Replace('>', ')');

        internal WheelView()
        {
            root = Box(null, "Death Lottery", 1920, 1080);
            try
            {
                var canvas = root.gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 2200;
                var scaler = root.gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1;
                root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                font = GameFont();
                var sheet = Load("emblems");
                for (int i = 0; i < atlas.Length; i++)
                    atlas[i] = SpriteOf(sheet, new Rect(i % 4 * 256, (1 - i / 4) * 256, 256, 256));
                wheel = Box(root, "Wheel", 1024, 1024);
                dialGroup = wheel.gameObject.AddComponent<CanvasGroup>();
                dialGroup.blocksRaycasts = false;
                glow = Picture(wheel, Art("glow"), 1280);
                rotor = Box(wheel, "Rotor", 1024, 1024);
                disc = Box(rotor, "Felt", 1024, 1024).gameObject.AddComponent<Disc>();
                disc.raycastTarget = false;
                Picture(rotor, Art("rim"), 1024);
                bulbsA = Art("bulbs_a");
                bulbsB = Art("bulbs_b");
                lamps = Picture(rotor, bulbsA, 1024);
                // Index 0 is the resting skull, then one face and one card per mood.
                hubs = new[] { Art("hub"), Art("hub_none"), Art("hub_good"), Art("hub_bad") };
                cards = new[] { Art("card_none", 64), Art("card_good", 64), Art("card_bad", 64) };
                hub = Picture(wheel, hubs[0], 384);
                pointer = Picture(wheel, Art("pointer"), 256, 0, 492).rectTransform;
                title = Label(root, 457, 1200, 124, 0xFFF0C8, 86);
                prompt = Label(root, -450, 1060, 82, 0xF1EEE4, 54);
                Discreet(prompt);
                frame = Picture(root, cards[0], 838);
                panel = frame.rectTransform;
                panel.sizeDelta = new Vector2(838, 250);
                frame.type = Image.Type.Sliced;
                resultBadge = Picture(panel, atlas[0], 158, -278);
                owner = Label(panel, 70, 520, 46, 0xFFCE72, 32, 90);
                heading = Label(panel, 10, 520, 100, 0x71FFCB, 70, 90);
                detail = Label(panel, -57, 534, 54, 0xFFF0C8, 37, 90);
                countdown = Label(root, -378, 1150, 52, 0xF1EEE4, 34);
                Discreet(countdown);
                music = new Music(root.gameObject);
            }
            catch { Dispose(); throw; }
        }

        void Layout(Wheel layout)
        {
            if (disc.Layout != null && disc.Layout.Weights.SequenceEqual(layout.Weights)) return;
            disc.Layout = layout;
            disc.SetVerticesDirty();
            while (emblems.Count < layout.Length)
                emblems.Add(Picture(disc.transform, atlas[0], 136));
            for (int i = 0; i < emblems.Count; i++)
            {
                var badge = emblems[i];
                badge.gameObject.SetActive(i < layout.Length);
                if (i >= layout.Length) continue;
                badge.sprite = atlas[layout.Kinds[i]];
                float arc = (float)layout.Width(i) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(356, 312, Mathf.InverseLerp(.125f, .45f, arc));
                float side = Mathf.Min(136, radius * arc);
                badge.rectTransform.anchoredPosition = Disc.Point((float)layout.Axis(i) * Mathf.Deg2Rad, radius);
                badge.rectTransform.sizeDelta = new Vector2(side, side);
            }
        }

        readonly List<TextMeshProUGUI> plates = new List<TextMeshProUGUI>();

        internal void Signs(List<(string text, Vector3 at)> signs)
        {
            var camera = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : null;
            while (plates.Count < signs.Count) plates.Add(Label(root, 0, 420, 40, 0xFFDB59, 28));
            for (int i = 0; i < plates.Count; i++)
            {
                var p = i < signs.Count && camera ? camera.WorldToViewportPoint(signs[i].at + Vector3.up * .9f) : Vector3.back;
                bool seen = p.z > 0 && p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1;
                plates[i].gameObject.SetActive(seen);
                if (!seen) continue;
                plates[i].text = $"{signs[i].text}   {Mathf.RoundToInt(p.z)} m";
                plates[i].rectTransform.anchoredPosition = new Vector2((p.x - .5f) * root.rect.width, (p.y - .5f) * root.rect.height);
            }
        }

        /// <summary>The scythe has stopped: light the winning wedge and let the skull react to it.</summary>
        void Verdict(Snapshot state, float landed)
        {
            bool lit = landed >= .1f;
            float t = Mathf.Max(0, landed - .1f), dark = lit ? .8f * Mathf.Clamp01(t / .15f) : 0;
            float beat = lit ? Mathf.Exp(-1.6f * t) * (.5f + .5f * Mathf.Cos(t * 16)) : 0;
            var mood = Rules.MoodOf((Prize)state.Kind);
            disc.Light(lit ? state.Index : -1, dark, .5f * beat);
            for (int i = 0; i < emblems.Count; i++)
            {
                bool won = lit && i == state.Index;
                float shade = won ? 1 : 1 - dark;
                emblems[i].color = new Color(shade, shade, shade, 1);
                emblems[i].rectTransform.localScale = Vector3.one * (won ? 1.12f + .16f * beat : 1);
            }
            hub.sprite = hubs[lit ? 1 + (int)mood : 0];
            lamps.enabled = !lit || mood != Mood.None;
            glow.color = !lit ? Disc.Ink(0xFF1659) : mood == Mood.Good ? Disc.Ink(0x21F59B) :
                mood == Mood.Bad ? Disc.Ink(0xFF2414) : new Color32(120, 140, 165, 110);
            float calm = Mathf.Exp(-2.2f * t), tilt = 0, hop = 0, grow = 1;
            if (lit && mood == Mood.Good) { hop = 34 * calm * Mathf.Abs(Mathf.Sin(t * 9)); grow += .1f * calm; }
            if (lit && mood == Mood.Bad) { tilt = 9 * calm * Mathf.Sin(t * 38); grow += .16f * calm; }
            if (lit && mood == Mood.None) tilt = -13 * Mathf.Clamp01(t / .5f);
            hub.rectTransform.anchoredPosition = new Vector2(0, hop);
            hub.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt);
            hub.rectTransform.localScale = Vector3.one * grow;
        }

        internal void Blip(bool good) => music.Blip(good);

        static string Key(InputKey input)
        {
            string key = InputManager.instance ?
                InputManager.instance.InputDisplayGet(input, KeyType.InputKey, default, null, 0) : input.ToString();
            key = key.ToUpperInvariant() switch
            {
                "LEFT BUTTON" => T("Left click", "Clic gauche"),
                "RIGHT BUTTON" => T("Right click", "Clic droit"),
                "MIDDLE BUTTON" => T("Middle click", "Clic molette"),
                "SPACE" => T("Space", "Espace"),
                _ => key
            };
            return "<color=#FFFB00>[" + key + "]</color>";
        }

        internal void Show(Snapshot state, int seconds, bool mine, bool corpse, string note)
        {
            bool result = state.Phase == Phase.Result;
            double age = state.Age;
            // Seconds since the scythe came to rest. The lit dial stays behind the card for a moment, then fades.
            float landed = state.Phase == Phase.Spinning ? (float)(age - Rules.Roll) : result ? (float)(Rules.Shine + age) : -1;
            float fade = result ? 1 - Mathf.Clamp01(((float)age - 1.6f) / .4f) : 1;
            bool dial = state.Phase == Phase.Waiting || state.Phase == Phase.Spinning || result && fade > 0;
            bool large = PlayerAvatar.instance && PlayerAvatar.instance.isDisabled;
            bool map = !large && MapToolController.instance && MapToolController.instance.Active;
            float size = large ? 750 : Mathf.Min(map ? 260 : 450, 7.5f * ModConfig.Size.Value);
            float offset = map ? -112 : 0;
            bool twoLines = !large && state.Name.Length > 13;
            float half = 540f * Screen.width / Screen.height;
            float inset = Mathf.Max(210, size * .65f);
            float x = large ? 0 : half - inset;
            wheel.gameObject.SetActive(dial);
            title.gameObject.SetActive(dial);
            prompt.gameObject.SetActive(state.Phase == Phase.Waiting);
            panel.gameObject.SetActive(result);
            countdown.gameObject.SetActive(seconds > 0);
            countdown.rectTransform.anchoredPosition = dial ? new Vector2(-half + 265, -316) : new Vector2(0, 430);
            countdown.rectTransform.sizeDelta = new Vector2(dial ? 490 : 1150, 150);
            if (seconds > 0)
                countdown.text = corpse ? T(
                    $"Exquisite Corpse   {seconds} s\n{Key(InputKey.Grab)} bite    {Key(InputKey.Jump)} hop",
                    $"Cadavre exquis   {seconds} s\n{Key(InputKey.Grab)} mordre    {Key(InputKey.Jump)} sauter") :
                    T($"Last Will   {seconds} s\nPress {Key(InputKey.Grab)} to ping", $"Dernière volonté   {seconds} s\nAppuie sur {Key(InputKey.Grab)} pour signaler");
            if (seconds > 0 && note != "") countdown.text += "\n" + Plain(note);
            bool changed = previousSerial != state.Serial;
            bool lit = landed >= .1f;
            if (landed < 0) sung = false;
            bool sting = lit && !sung;
            sung |= lit;
            int ticks = 0;
            if (dial)
            {
                Layout(state.Layout);
                disc.Animate();
                Verdict(state, landed);
                dialGroup.alpha = title.alpha = fade;
                title.rectTransform.anchoredPosition = new Vector2(x, large ? 457 : offset + size / 2 + (twoLines ? 61 : 42));
                title.rectTransform.sizeDelta = new Vector2(large ? 1300 : 2 * inset - 24, large ? 124 : twoLines ? 104 : 62);
                title.fontSizeMax = large ? 86 : 38;
                title.fontSizeMin = prompt.fontSizeMin = twoLines ? 11 : 14;
                string gap = twoLines ? "\n" : " ";
                title.text = T(state.Name + "'s" + gap + "last spin", "Dernier tour de" + gap + state.Name).ToUpperInvariant();
                prompt.rectTransform.anchoredPosition = new Vector2(x, large ? -450 : offset - size / 2 - (twoLines ? 46 : 34));
                prompt.rectTransform.sizeDelta = new Vector2(large ? 1100 : 2 * inset - 24, large ? 80 : twoLines ? 84 : 46);
                prompt.fontSizeMax = large ? 54 : 28;
                prompt.text = mine ? T($"Press {Key(InputKey.Jump)} to spin", $"Appuie sur {Key(InputKey.Jump)} pour tourner") :
                    T("Waiting for", "En attente de") + gap + Plain(state.Name);
                wheel.anchoredPosition = new Vector2(x, large ? -10 : offset);
                wheel.localScale = Vector3.one * (size / 1024);
                double angle = state.Phase == Phase.Waiting ? 0 : Rules.Angle(state.Stop, result ? Rules.Spin : age);
                int passed = Rules.Pegs(angle);
                if (!changed && previous != Phase.Idle) ticks = Math.Max(0, passed - crossed);
                crossed = passed;
                rotor.localRotation = Quaternion.Euler(0, 0, (float)angle);
                foreach (var e in emblems) e.rectTransform.localRotation = Quaternion.Inverse(rotor.localRotation);
                lamps.sprite = ((int)(Time.unscaledTime * (lit ? 13 : 6)) & 1) == 0 ? bulbsA : bulbsB;
                flick = ticks > 0 ? 1 : Mathf.Max(0, flick - Time.unscaledDeltaTime * 9);
                pointer.localRotation = Quaternion.Euler(0, 0, -17 * flick * flick);
            }
            if (result)
            {
                float scale = large ? 1 : Mathf.Clamp((inset - 12) / 419, .47f, .68f);
                panel.localScale = Vector3.one * scale;
                panel.anchoredPosition = new Vector2(large ? 0 : half - 419 * scale - 12, large ? -330 : offset - size * .36f);
                var mood = Rules.MoodOf(state.Result);
                frame.sprite = cards[(int)mood];
                heading.color = Disc.Ink(mood == Mood.Good ? 0x71FFCB : mood == Mood.Bad ? 0xFF7D6B : 0xC9D3DF);
                resultBadge.sprite = atlas[state.Kind];
                owner.text = state.Name;
                heading.text = Name(state.Kind).ToUpperInvariant();
                detail.text = Message(state.Result, state.Amount, state.Name);
            }
            music.Play(state.Tune, state.Waited, state.Phase, age, ticks, sting, state.Kind);
            previous = state.Phase;
            previousSerial = state.Serial;
        }

        public void Dispose()
        {
            music?.Dispose();
            if (root) Object.Destroy(root.gameObject);
            foreach (var obj in owned) if (obj) Object.Destroy(obj);
        }
    }
}
