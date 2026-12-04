using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Breach.UI {
 // 14주차 확정(12-04): 가운데 사다리 영역 HUD. 시안 _도구/시안14주차/tabs/03_hud.js(요소) + 13_hud2.js hudBase(2차 묶음)
 //  교수 13주차 원문 [5009.7~5020.1] "전투기 카피시나 세련된 SF영화에서 나오는 수치나 그리드 디자인", [5253.1~5273.8] "광원에 명도차",
 //  사용자 1차 체크 G "D. 밝기 차이 그리드 + 모서리만 빼고 … D빼는 대신 숨쉬는 이펙트 좋겠다".
 //  바이저 .6 · 눈금 테이프 .5 · 피치 래더 .7 · 흐르는 레인 .8 · 서버 조준 고리 .6×.55, 전체 밝기 = breath(t) = (.46 + .16 sin πt) / .62.
 //  색: 바탕 HUD 는 턴 색(내 턴 청록 · 상대 턴 빨강 · 동시 발동 금색), 조준 고리는 상대 서버 빨강 · 내 서버 청록.
 //  판 좌표 그대로(판 582,129,800×716 · 채널 702/982/1262 · 서버 200/777)라 발동 카메라를 따라간다(CombatPresentation.TrackLayer).
 public sealed class HudFx : MonoBehaviour {
  public static readonly Color Cy = new Color(56 / 255f, 217 / 255f, 1), Rd = new Color(1, 59 / 255f, 87 / 255f), Gd = new Color(1, 196 / 255f, 56 / 255f), Core = new Color(233 / 255f, 251 / 255f, 1);
  static readonly float[] X = { 702, 982, 1262 }; const float Top = 200, Bottom = 777, CX = 982, CY = 487;
  static readonly Rect B = new Rect(582, 129, 800, 716);
  BattleController c; FxPainter g; RectTransform root; readonly List<TextMeshProUGUI> pitchLabels = new List<TextMeshProUGUI>(); TextMeshProUGUI pkt, rnd; float clock;

  public static float Breath(float t) { return (.46f + .16f * Mathf.Sin(t * Mathf.PI)) / .62f; }
  public static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
  public static float EOut(float t) { t = Mathf.Clamp01(t); return 1 - (1 - t) * (1 - t) * (1 - t); }
  // 22_fxlock.js hash (Math.imul 두 번)
  public static float Hash(int v) { uint n = (uint)v; n = (n ^ (n >> 16)) * 0x45d9f3bu; n = (n ^ (n >> 16)) * 0x45d9f3bu; n ^= n >> 16; return n / 4294967296f; }

  public void Initialize(BattleController controller) {
   c = controller;
   root = c.presentation ? c.presentation.TrackedLayerUnderServers("가운데 HUD") : Ui.Rect("가운데 HUD", c.game.transform, 0, 0, 1920, 1080);
   g = FxPainter.Create("HUD 그림", root);
   // 피치 래더 숫자: 줄 4 × 칸 2 × 양끝
   float[] ys = { 297, 430, 563, 697 }; string[] ns = { "10", "05", "05", "10" };
   for (int r = 0; r < 4; r++) for (int gap = 0; gap < 2; gap++) for (int side = 0; side < 2; side++) {
    float x = side == 0 ? X[gap] + 26 : X[gap + 1] - 26; var t = Ui.Text("피치 숫자", root, side == 0 ? x : x - 40, ys[r] - 12 - 9, 40, 18, ns[r], c.font, 13, Cy);
    t.alignment = side == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right; t.textWrappingMode = TextWrappingModes.NoWrap; pitchLabels.Add(t);
   }
   pkt = Box("PKT", 600 + 4, 563); rnd = Box("RND", 1364 - 66, 563);
  }
  TextMeshProUGUI Box(string name, float x, float y) { var t = Ui.Text("테이프 값 " + name, root, x, y - 14, 62, 28, name + " 00", c.font, 15, Cy); t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; return t; }

  void LateUpdate() {
   if (!c || !g) return;
   bool on = c.game.activeSelf && c.State != null && !c.result.activeSelf;
   if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
   if (!on) return;
   clock += c.Paused ? 0 : Time.unscaledDeltaTime; float t = clock, b = Breath(t);
   var st = c.State; int phase = st.Phase == 2 ? 2 : st.Actor == 0 ? 0 : 1; Color ink = phase == 0 ? Cy : phase == 1 ? Rd : Gd;
   g.Begin();
   Visor(g, t, .6f * b, ink); Tapes(g, t, .5f * b, ink); Pitch(g, t, .7f * b, ink); Lanes(g, t, .8f * b, ink);
   for (int i = 0; i < 3; i++) { Reticle(g, new Vector2(X[i], Top), 50, Rd, t, .6f * .55f * b, i % 2 == 1 ? -1 : 1); Reticle(g, new Vector2(X[i], Bottom), 50, Cy, t, .6f * .55f * b, i % 2 == 1 ? 1 : -1); }
   g.End();
   // 글자: 피치 숫자(가운데 줄일수록 밝게), 테이프 값(PKT = 내 장전 합, RND = 라운드)
   float[] ys = { 297, 430, 563, 697 };
   for (int i = 0; i < pitchLabels.Count; i++) { float f = 1 - Mathf.Abs(ys[i / 4] - CY) / 300; pitchLabels[i].color = A(ink, (.4f + .5f * f) * .7f * b); }
   int power = 0; for (int lane = 0; lane < 3; lane++) power += st.Power[0, lane];
   string p = "PKT " + power.ToString("00"), r = "RND " + st.Round.ToString("00");
   if (pkt.text != p) pkt.text = p; if (rnd.text != r) rnd.text = r; pkt.color = rnd.color = A(ink, .5f * b);
  }

  // ---------- 그리기 도구 (canvas 함수를 FxPainter 로) ----------
  public static void Arc(FxPainter g, Vector2 c, float r, float a0, float a1, Color col, float w) {
   if (col.a <= 0 || r <= 0) return; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) * r / 10), 2, 96); var pts = new Vector2[n + 1];
   for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(a0, a1, i / (float)n); pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
   g.Stroke(pts, w, col);
  }
  public static void Taper(FxPainter g, Vector2 a, Vector2 b, float w0, float w1, Color c) {
   if (c.a <= 0) return; var d = b - a; float L = d.magnitude; if (L < .01f) return; var n = new Vector2(-d.y, d.x) / L;
   g.FillPoly(new[] { a + n * w0 / 2, b + n * w1 / 2, b - n * w1 / 2, a - n * w0 / 2 }, c);
  }
  static void Seg(FxPainter g, Vector2 a, Vector2 b, Color c, float w) { if (c.a > 0) g.Line(a, b, w, c); }
  static void Dashed(FxPainter g, Vector2 a, Vector2 b, float on, float off, float w, Color c) {
   float len = Vector2.Distance(a, b); if (len <= 0 || c.a <= 0) return; var d = (b - a) / len;
   for (float s = 0; s < len; s += on + off) g.Line(a + d * s, a + d * Mathf.Min(len, s + on), w, c);
  }
  // 굵기 변화 + 끊김 선(03_hud.js hudLine)
  static void HudLine(FxPainter g, Vector2 a, Vector2 b, Color c, float wMax) {
   float[,] segs = { { 0, .42f, .6f, wMax }, { .42f, .6f, wMax, wMax }, { .66f, .8f, wMax * .7f, .6f }, { .86f, .9f, 1.2f, 1.2f }, { .94f, 1, .6f, .6f } };
   for (int i = 0; i < 5; i++) Taper(g, Vector2.Lerp(a, b, segs[i, 0]), Vector2.Lerp(a, b, segs[i, 1]), segs[i, 2], segs[i, 3], c);
  }
  // 꺾인 모서리 괄호(03_hud.js bracket)
  public static void Bracket(FxPainter g, Vector2 p, float sx, float sy, float len, Color c, float w = 4) {
   Taper(g, p, p + new Vector2(sx * len, 0), w, .6f, c); Taper(g, p, p + new Vector2(0, sy * len), w, .6f, c);
   var d = A(c, c.a * .7f); Seg(g, p + new Vector2(sx * (len + 8), 0), p + new Vector2(sx * (len + 14), 0), d, 1); Seg(g, p + new Vector2(0, sy * (len + 8)), p + new Vector2(0, sy * (len + 14)), d, 1);
  }
  public static void Hex(FxPainter g, Vector2 c, float r, Color col, float w) { var p = new Vector2[6]; for (int i = 0; i < 6; i++) { float q = Mathf.PI / 3 * i + Mathf.PI / 6; p[i] = c + new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * r; } g.StrokeClosed(p, w, col); }

  // ---------- HUD 요소 ----------
  static void Pitch(FxPainter g, float t, float a, Color ink) {
   float[] ys = { 297, 430, 563, 697 };
   foreach (float y in ys) {
    bool below = y > CY; float f = 1 - Mathf.Abs(y - CY) / 300;
    for (int gap = 0; gap < 2; gap++) {
     float L = X[gap], R = X[gap + 1], mid = (L + R) / 2;
     foreach (var (x1, x2) in new[] { (L + 30, mid - 22), (R - 30, mid + 22) }) {
      if (below) Dashed(g, new Vector2(x1, y), new Vector2(x2, y), 12, 7, 2, A(ink, (.35f + .4f * f) * a));
      else HudLine(g, new Vector2(x1, y), new Vector2(x2, y), A(ink, (.35f + .5f * f) * a), 3.5f);
      Seg(g, new Vector2(x2, y), new Vector2(x2, y + (below ? -12 : 12)), A(ink, (.5f + .4f * f) * a), 2);
     }
    }
   }
   float p = .6f + .4f * Mathf.Sin(t * 2.2f); Arc(g, new Vector2(CX, CY), 20, 0, 6.2832f, A(ink, .5f * a * p), 1.5f);
   var w = A(ink, .8f * a);
   g.Stroke(new[] { new Vector2(CX - 58, CY), new Vector2(CX - 34, CY), new Vector2(CX - 26, CY + 10) }, 2.5f, w);
   g.Stroke(new[] { new Vector2(CX + 58, CY), new Vector2(CX + 34, CY), new Vector2(CX + 26, CY + 10) }, 2.5f, w);
  }
  public static void Reticle(FxPainter g, Vector2 p, float r, Color c, float t, float a, float dir) {
   for (int i = 0; i < 4; i++) { float s = t * .6f * dir + i * Mathf.PI / 2; Arc(g, p, r, s, s + .9f, A(c, .9f * a), 3); Arc(g, p, r, s + 1, s + 1.25f, A(c, .5f * a), 1.2f); }
   for (int i = 0; i < 24; i++) { float an = i / 24f * 6.2832f - t * .25f * dir, r0 = r + 8, r1 = r + (i % 6 == 0 ? 18 : 12); var d = new Vector2(Mathf.Cos(an), Mathf.Sin(an)); Seg(g, p + d * r0, p + d * r1, A(c, (i % 6 == 0 ? .8f : .3f) * a), i % 6 == 0 ? 2 : 1); }
  }
  static void Tapes(FxPainter g, float t, float a, Color ink) {
   foreach (var (x, side) in new[] { (B.x + 18, 1f), (B.xMax - 18, -1f) }) {
    float top = B.y + 90, bot = B.yMax - 90; Seg(g, new Vector2(x, top), new Vector2(x, bot), A(ink, .35f * a), 1);
    float off = (t * 22) % 24;
    for (float y = top + off; y < bot; y += 24) { bool big = Mathf.RoundToInt((y - off) / 24) % 4 == 0; float fade = 1 - Mathf.Abs(y - CY) / (bot - top) * 1.6f; Seg(g, new Vector2(x, y), new Vector2(x + side * (big ? 16 : 8), y), A(ink, Mathf.Clamp01(fade) * .9f * a), big ? 2 : 1); }
    const float VY = 563; float bx = side > 0 ? x + 4 : x - 66;
    g.FillRect(bx, VY - 14, 62, 28, new Color(4 / 255f, 14 / 255f, 20 / 255f, .9f * a)); g.StrokeRect(bx, VY - 14, 62, 28, 1.5f, A(ink, a));
   }
   float yb = B.y + 14;
   for (float x = B.x + 60; x <= B.xMax - 60; x += 20) { bool ch = false; foreach (var lx in X) if (Mathf.Abs(lx - x) < 10) ch = true; float f = 1 - Mathf.Abs(x - CX) / 420; Seg(g, new Vector2(x, yb), new Vector2(x, yb + (ch ? 14 : 6)), A(ink, Mathf.Clamp01(f) * .9f * a + (ch ? .3f : 0)), ch ? 2 : 1); }
   foreach (var x in X) g.FillPoly(new[] { new Vector2(x, yb + 18), new Vector2(x - 6, yb + 28), new Vector2(x + 6, yb + 28) }, A(ink, .9f * a));
  }
  static void Visor(FxPainter g, float t, float a, Color ink) {
   const float R = 3000, span = .13f;
   foreach (var (cy, s0) in new[] { (B.y + 10 + R, -Mathf.PI / 2), (B.yMax - 10 - R, Mathf.PI / 2) }) {
    float[,] parts = { { -1, -.62f, .35f, 1.4f }, { -.55f, -.2f, .55f, 2 }, { -.15f, .15f, .95f, 4.5f }, { .2f, .55f, .55f, 2 }, { .62f, 1, .35f, 1.4f } };
    var c0 = new Vector2(CX, cy);
    for (int i = 0; i < 5; i++) Arc(g, c0, R, s0 + parts[i, 0] * span, s0 + parts[i, 1] * span, A(ink, parts[i, 2] * a), parts[i, 3]);
    for (int k = -14; k <= 14; k++) { float an = s0 + k * .006f; bool big = k % 7 == 0; float r0 = R + (cy > CY ? 6 : -6), r1 = R + (cy > CY ? (big ? 20 : 12) : -(big ? 20 : 12)); var d = new Vector2(Mathf.Cos(an), Mathf.Sin(an)); Seg(g, c0 + d * r0, c0 + d * r1, A(ink, (1 - Mathf.Abs(k) / 15f) * .8f * a), big ? 2 : 1); }
   }
   const float RS = 1600, sp = .12f;
   foreach (var (cx, s0) in new[] { (B.x + 22 + RS, Mathf.PI), (B.xMax - 22 - RS, 0f) }) {
    float[,] parts = { { -1, -.45f, .3f, 1.4f }, { -.35f, .35f, .8f, 3.5f }, { .45f, 1, .3f, 1.4f } };
    for (int i = 0; i < 3; i++) Arc(g, new Vector2(cx, CY), RS, s0 + parts[i, 0] * sp, s0 + parts[i, 1] * sp, A(ink, parts[i, 2] * a), parts[i, 3]);
   }
   float p = .5f + .5f * Mathf.Sin(t * 1.5f); g.GlowFlat(new Vector2(CX, B.y + 14), 110, ink, .22f * p * a); g.GlowFlat(new Vector2(CX, B.yMax - 14), 110, ink, .22f * p * a);
  }
  static void Lanes(FxPainter g, float t, float a, Color ink) {
   for (int i = 0; i < 3; i++) { float x = X[i]; for (int k = 0; k < 4; k++) {
    float y0 = Top + 52, y1 = Bottom - 52, L = y1 - y0, s = Mathf.Repeat(t * .25f + k * .25f + i * .13f, 1), ya = y0 + L * s, yb = Mathf.Min(y1, ya + 60);
    Taper(g, new Vector2(x - 7, ya), new Vector2(x - 7, yb), .5f, 3, A(ink, .6f * a));
    if (ya + 30 < y1) Taper(g, new Vector2(x + 7, ya + 30), new Vector2(x + 7, Mathf.Min(y1, ya + 80)), 2.5f, .5f, A(ink, .4f * a)); } }
  }

  // ---------- 잠금 (13_hud2.js lockAt + 31_fxlock2.js A 괄호 + 효과 겉테) ----------
  // k 0 → 1: 네 모서리 괄호 110 → 54 px, 1 에서 마름모. 글자는 호출하는 쪽(TMP)이 그린다
  public static void LockAt(FxPainter g, Vector2 p, float k, Color c, float a, float t) {
   if (a <= 0) return; float d = Mathf.Lerp(110, 54, EOut(k)); bool done = k >= 1; float blink = done ? (Mathf.FloorToInt(t * 8) % 2 == 1 ? 1 : .6f) : 1;
   foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) Bracket(g, p + new Vector2(sx * d, sy * d), -sx, -sy, 18, A(c, a * blink * (.4f + .6f * k)), 4);
   if (done) g.StrokeClosed(new[] { p + new Vector2(0, -42.43f), p + new Vector2(42.43f, 0), p + new Vector2(0, 42.43f), p + new Vector2(-42.43f, 0) }, 2, A(c, a));
  }
  public static float LockBlink(float k, float t) { return k >= 1 ? (Mathf.FloorToInt(t * 8) % 2 == 1 ? 1 : .6f) : 1; }
  // 효과 번호(ActivateFx) → 겉테 결: 0 빛 띠 · 1 글리치 · 2 헥스 · 3 스트림 · 4 락온
  public static int RingKind(int pick) { return pick == ActivateFx.Glitch ? 1 : pick == ActivateFx.Hexes ? 2 : pick == ActivateFx.Stream ? 3 : pick == ActivateFx.Lockon ? 4 : 0; }
  public const string HexDigits = "0123456789ABCDEF";
  // 겉테 반지름 140 → 88. 스트림 글자는 digits 에(18개, 없으면 건너뜀) 자리·글자·밝기를 넣는다
  public static void EffectRing(FxPainter g, int kind, Vector2 p, float k, float t, IList<TextMeshProUGUI> digits) {
   float R = Mathf.Lerp(140, 88, EOut(k)), s = Mathf.Clamp01(k * 1.6f);
   if (digits != null) foreach (var d in digits) if (d.gameObject.activeSelf != (kind == 3 && s > 0)) d.gameObject.SetActive(kind == 3 && s > 0);
   if (s <= 0) return;
   if (kind == 0) { Arc(g, p, R, 0, 6.2832f, A(Cy, .15f * s), 1); float q = t * 2.4f; Arc(g, p, R, q, q + .9f, A(Core, .95f * s), 4); Arc(g, p, R, q - .5f, q, A(Cy, .4f * s), 3); }
   else if (kind == 1) {
    float j = Hash(Mathf.FloorToInt(t * 20)); var cols = new[] { (Rd, -4f), (Cy, 4f), (Color.white, 0f) };
    for (int n = 0; n < 3; n++) for (int i = 0; i < 4; i++) { float q = i * 1.571f + .35f + (n < 2 ? (j - .5f) * .12f : 0); Arc(g, p + new Vector2(cols[n].Item2, 0), R, q, q + .85f, A(cols[n].Item1, (n < 2 ? .5f : .9f) * s), n < 2 ? 2 : 3); }
   }
   else if (kind == 2) { for (int i = 0; i < 8; i++) { float q = i / 8f * 6.2832f + t * .5f; Hex(g, p + new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * R, i % 2 == 1 ? 7 : 11, A(Cy, (i % 2 == 1 ? .35f : .9f) * s), i % 2 == 1 ? 1 : 2); } }
   else if (kind == 3) {
    if (digits != null) for (int i = 0; i < digits.Count && i < 18; i++) {
     float q = i / 18f * 6.2832f - t * .9f; var d = digits[i]; d.rectTransform.anchoredPosition = new Vector2(p.x + R * Mathf.Cos(q), -(p.y + R * Mathf.Sin(q)));
     string ch = HexDigits[Mathf.FloorToInt(Hash(i + Mathf.FloorToInt(t * 8) * 31) * 16) % 16].ToString(); if (d.text != ch) d.text = ch;
     d.fontSize = i % 3 != 0 ? 12 : 16; d.color = A(Cy, (i % 3 != 0 ? .3f : 1) * s);
    }
   }
   else foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) Bracket(g, p + new Vector2(sx * R * .78f, sy * R * .78f), -sx, -sy, 10, A(Cy, .45f * s), 1.5f);
  }
 }
}
