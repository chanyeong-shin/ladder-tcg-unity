using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.UI
{
    // 14주차 확정(12-04): 타이틀 "두 망 조리개 + 글리치". 시안 _도구/시안14주차/tabs/41_title3.js E(5차) + 51_title4.js E(6차).
    //  사용자 4차 체크 title2 D "원래 연출과 합쳐봐", 5차 체크 E "위에 투 네트워크 서버 가려지는데 없엘까? 그리고 180이 플래이방법 위에있어서 어섹함".
    //  지금 입장 연출(TitleBBackdrop) 위에: 비네트(.75 ~ 2.05초) → 0.6초 맞닿는 점(조준경 가운데)에서 조리개가 생겨 돌며 열림(.75 ~ 2.4초,
    //  호 90° · 굵기 18 → 34° · 굵기 8, 반지름 36 → 342) → 2.05 ~ 2.8초 테 · 눈금 · 격자 · 숫자 000 · 090 · 270(180 은 메뉴와 겹쳐 뺌).
    //  호는 왼쪽 청록 · 오른쪽 적색(갈림선과 같은 편), 글리치 세기 × 30 px 만큼 어긋남. 대기(4.4초 뒤): 호 폭 · 굵기가 숨쉬고 4초마다 .15초 작은 글리치(Kick).
    //  메뉴 왼쪽 작은 조준 고리(r 14)가 고른 메뉴를 따라감.
    // 좌표는 시안의 1920 × 1080 그대로(이 RectTransform 을 1/1.5 로 줄여 1280 타이틀 판에 얹는다).
    public sealed class TitleScope : MaskableGraphic
    {
        const float CX = 960, CYY = 430, R = 330;
        static readonly Color Teal = C(87, 220, 244), Rose = C(255, 82, 107), Logo = C(241, 247, 255), Cy = C(56, 217, 255);
        static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
        static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
        static float Clamp(float v) { return Mathf.Clamp01(v); }
        static float EOut(float v) { v = Clamp(v); return 1 - (1 - v) * (1 - v) * (1 - v); }
        static float Io(float u, float a, float b) { return Clamp((u - a) / (b - a)); }
        public static float Breath(float t) { return (.46f + .16f * Mathf.Sin(t * Mathf.PI)) / .62f; }

        TitleBScreen owner; readonly List<TMP_Text> nums = new List<TMP_Text>(); float idle, focusFrom, focusTo, focusAt = -1; int focus;
        public float U { get; private set; }
        public bool Kick { get { return U > 4.4f && ((U - 4.4f) % 4) < .15f; } }

        public static TitleScope Create(TitleBScreen screen, Transform root, TMP_FontAsset font)
        {
            var r = Ui.Rect("B 조준경 - 두 망 조리개", root, 0, 0, 1920, 1080); r.localScale = Vector3.one / 1.5f;
            var s = r.gameObject.AddComponent<TitleScope>(); s.owner = screen; s.raycastTarget = false;
            foreach (var (label, x, y) in new[] { ("000", CX, CYY - (R + 36)), ("090", CX + R + 40, CYY), ("270", CX - R - 40, CYY) })
            {
                var t = Ui.Text("조준경 숫자 " + label, r, x - 40, y - 14, 80, 28, label, font, 18, Teal); t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.characterSpacing = 2 * 100 / 18f; s.nums.Add(t);
            }
            return s;
        }

        void Update()
        {
            if (!owner) return;
            idle = owner.Ready ? idle + Time.unscaledDeltaTime : 0;
            U = owner.IntroTime + idle;
            // 메뉴 고리: 마우스가 올라간 메뉴, 없으면 고른(선택된) 메뉴, 없으면 첫 메뉴
            var menus = owner.Menus; int f = -1;
            for (int i = 0; i < menus.Length; i++) if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)menus[i].transform, Input.mousePosition, null)) f = i;
            if (f < 0 && UnityEngine.EventSystems.EventSystem.current) { var sel = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject; for (int i = 0; i < menus.Length; i++) if (sel == menus[i].gameObject) f = i; }
            if (f < 0) f = focus;
            if (f != focus || focusAt < 0) { focusFrom = focusAt < 0 ? f : Mathf.Lerp(focusFrom, focusTo, EOut((Time.unscaledTime - focusAt) / .25f)); focusTo = f; focus = f; focusAt = Time.unscaledTime; }
            float a = Io(U, 2.05f, 2.8f); foreach (var n in nums) n.color = A(Teal, .8f * a);
            SetVerticesDirty();
        }

        // ---------- 그리기 ----------
        VertexHelper vh;
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i = vh.currentVertCount; vh.AddVert(new Vector3(a.x, -a.y), ca, Vector2.zero); vh.AddVert(new Vector3(b.x, -b.y), cb, Vector2.zero); vh.AddVert(new Vector3(c.x, -c.y), cc, Vector2.zero); vh.AddVert(new Vector3(d.x, -d.y), cd, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }
        void Line(Vector2 a, Vector2 b, float w, Color c) { if (c.a <= 0) return; var d = b - a; if (d.sqrMagnitude < 1e-4f) return; var n = new Vector2(-d.y, d.x).normalized * w / 2; Quad(a + n, b + n, b - n, a - n, c, c, c, c); }
        void Arc(Vector2 o, float r, float a0, float a1, Color c, float w)
        {
            if (c.a <= 0 || r <= 0) return; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) * r / 8), 2, 128);
            for (int i = 0; i < n; i++) { float p = Mathf.Lerp(a0, a1, i / (float)n), q = Mathf.Lerp(a0, a1, (i + 1) / (float)n); Vector2 dp = new Vector2(Mathf.Cos(p), Mathf.Sin(p)), dq = new Vector2(Mathf.Cos(q), Mathf.Sin(q)); Quad(o + dp * (r + w / 2), o + dq * (r + w / 2), o + dq * (r - w / 2), o + dp * (r - w / 2), c, c, c, c); }
        }
        // radialGradient(960, 470, 260 → 1150): 0 → .7a
        void Vignette(float a)
        {
            if (a <= 0) return; var o = new Vector2(CX, 470); const int seg = 64, steps = 10; const float r0 = 260, r1 = 1150;
            for (int s = 0; s < steps; s++)
            {
                float ra = Mathf.Lerp(r0, r1, s / (float)steps), rb = Mathf.Lerp(r0, r1, (s + 1) / (float)steps); Color ca = new Color(0, 0, 0, .7f * a * s / steps), cb = new Color(0, 0, 0, .7f * a * (s + 1) / steps);
                for (int i = 0; i < seg; i++) { float p = i * Mathf.PI * 2 / seg, q = (i + 1) * Mathf.PI * 2 / seg; Vector2 dp = new Vector2(Mathf.Cos(p), Mathf.Sin(p)), dq = new Vector2(Mathf.Cos(q), Mathf.Sin(q)); Quad(o + dp * ra, o + dq * ra, o + dq * rb, o + dp * rb, ca, ca, cb, cb); }
            }
            // 화면 구석((0, 1080)까지 1137)도 반지름 1150 안이라 바깥 채우기는 없다
        }
        static float Rnd(float a, float b = 0, float c = 0) { return TitleBBackdrop.Rnd(a, b, c); }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            vh = v; v.Clear(); if (!owner) return;
            float u = U, t = U, b = Breath(t); var o = new Vector2(CX, CYY);
            Vignette(Io(u, .75f, 2.05f));
            if (u >= .6f)
            {
                float op = EOut(Io(u, .75f, 2.4f)), jit = TitleBBackdrop.GlitchLevel(u) * 30 + (Kick ? 12 : 0);
                bool idling = u > 4.4f && op >= 1;
                float r = Mathf.Lerp(36, R + 12, op), sp = idling ? Mathf.Lerp(.45f, .75f, b) : Mathf.Lerp(1.571f, .6f, op), w = idling ? Mathf.Lerp(10, 6, b) : Mathf.Lerp(18, 8, op), rot = (1 - op) * 2.4f;
                int tick = Mathf.FloorToInt(t * 24);
                for (int i = 0; i < 4; i++) { float q = i * 1.571f + .785f + rot; float off = jit > 0 ? (Rnd(tick, i) - .5f) * jit : 0; Arc(o + new Vector2(off, 0), r, q - sp / 2, q + sp / 2, A(Mathf.Cos(q) < 0 ? Teal : Rose, .95f), w); }
                for (int i = 0; i < 4; i++) { float q = i * 1.571f + .785f - rot; Arc(o, r - w - 6, q - sp * .3f, q + sp * .3f, A(Teal, .4f), 2); }
                // 테 · 눈금 · 격자
                float a = Io(u, 2.05f, 2.8f);
                if (a > 0)
                {
                    Arc(o, R, 0, Mathf.PI * 2, A(Teal, .3f * a), 1.5f);
                    float ta = a * (u > 4.4f ? b : 1); int n = Mathf.FloorToInt(72 * a); float tr = R - 20;
                    for (int i = 0; i < n; i++) { float q = i / 72f * 6.2832f - 1.571f + t * .05f; bool big = i % 18 == 0, mid = i % 6 == 0; float r1 = tr - (big ? 22 : mid ? 12 : 6); var d = new Vector2(Mathf.Cos(q), Mathf.Sin(q)); Line(o + d * tr, o + d * r1, big ? 3 : mid ? 2 : 1, A(big ? Logo : Teal, ta * (big ? 1 : mid ? .6f : .25f))); }
                    float gr = R - 30;
                    for (float x = CX - R; x <= CX + R; x += 40) { float dx = x - CX; if (Mathf.Abs(dx) >= gr) continue; float h = Mathf.Sqrt(gr * gr - dx * dx); Line(new Vector2(x, CYY - h), new Vector2(x, CYY + h), 1, A(Teal, (Mathf.Abs(dx) < .5f ? .2f : .06f) * a)); }
                    for (float y = CYY - R; y <= CYY + R; y += 40) { float dy = y - CYY; if (Mathf.Abs(dy) >= gr) continue; float h = Mathf.Sqrt(gr * gr - dy * dy); Line(new Vector2(CX - h, y), new Vector2(CX + h, y), 1, A(Teal, (Mathf.Abs(dy) < .5f ? .2f : .06f) * a)); }
                }
            }
            // 메뉴 고리(메뉴 입장 3.7초 + .4초 뒤)
            if (u > 4.1f)
            {
                float ma = Io(u, 4.1f, 4.2f), my = 745 + 69 * Mathf.Lerp(focusFrom, focusTo, EOut((Time.unscaledTime - focusAt) / .25f)), mx = 840; var m = new Vector2(mx, my);
                Arc(m, 14, 0, Mathf.PI * 2, A(Cy, ma), 2); Line(new Vector2(mx - 24, my), new Vector2(mx - 18, my), 2, A(Cy, ma)); Line(new Vector2(mx + 18, my), new Vector2(mx + 24, my), 2, A(Cy, ma));
            }
        }
    }
}
