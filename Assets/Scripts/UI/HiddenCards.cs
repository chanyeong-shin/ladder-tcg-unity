using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Breach.UI {
 // 14주차 확정(12-04): 상대 강화 카드(제로데이·방화벽·버퍼 오버플로)는 동시 발동 때까지 숨긴다.
 //  시안 _도구/시안14주차/tabs/11_hide2.js E + 21_fix3.js(3차 고침), 사용자 1차 체크 "좋긴한데, 암호카드 내고 다른카드내는것은?", 2차 체크 E "다른 요소랑 안겹치게만 하자".
 //  ① 상대가 내는 동안 카드에 붉은 노이즈(8×12칸, 12번/초 바뀜)를 덮는다(CardTransferFx). 스캔 때는 아직 안 지나간 아랫부분만.
 //  ② 스캔이 끝나면 소켓 창 위 「카드 실행」 글자 오른쪽 빈자리(x 427~499, y 299~333)에 도는 노이즈 마름모(24 px)가 한 장마다 하나 남는다.
 //  ③ 동시 발동 때 낸 순서대로 표식 자리에서 소켓으로 .3초에 돌아와 .6초에 노이즈가 왼쪽부터 걷히며(복호화) 이름이 위에 타자로 찍힌다. 한 장 1.3초.
 public sealed class HiddenCards : MonoBehaviour {
  public static readonly Color Red = new Color(1, .23f, .34f), Dark = new Color(60 / 255f, 10 / 255f, 18 / 255f);
  static readonly Vector2[] Spots = { new Vector2(444, 316), new Vector2(482, 316) };
  BattleController c; FxPainter paint; readonly List<float> born = new List<float>(); float clock;
  public int Count { get { return born.Count; } }

  public void Initialize(BattleController controller) {
   c = controller;
   var layer = Ui.Rect("상대 암호화 카드 표식", c.game.transform, 0, 0, 1920, 1080); layer.SetAsLastSibling();
   paint = FxPainter.Create("암호 표식", layer);
  }
  public void Clear() { born.Clear(); if (paint) { paint.Begin(); paint.End(); } }
  // 스캔이 끝난 상대 강화 카드 한 장
  public void Add() { born.Add(clock); }
  // 공개할 때 가장 먼저 낸 표식을 빼고 그 자리를 돌려준다
  public Vector2 Take() { var p = Spot(0, Mathf.Max(1, born.Count)); if (born.Count > 0) born.RemoveAt(0); return p; }
  static Vector2 Spot(int i, int n) { if (n <= 2) return Spots[Mathf.Min(i, 1)]; return Vector2.Lerp(Spots[0], Spots[1], i / (float)(n - 1)); }

  void Update() {
   if (!c || !paint) return;
   clock += Time.unscaledDeltaTime * (c.Paused ? 0 : 1);
   bool on = c.game.activeSelf && c.State != null;
   paint.Begin();
   if (on) for (int i = 0; i < born.Count; i++) {
    float k = 1 - Mathf.Pow(1 - Mathf.Clamp01((clock - born[i]) / .45f), 3), t = clock;
    float s = Mathf.Lerp(4, 12, k) * (born.Count > 2 ? 2f / born.Count + .2f : 1);
    Vector2 p = Spot(i, born.Count);
    var d = Diamond(p, s, Mathf.PI / 4 + t * .6f);
    paint.FillPoly(d, new Color(Dark.r, Dark.g, Dark.b, .95f));
    paint.StrokeClosed(d, 2, new Color(Red.r, Red.g, Red.b, .7f + .3f * Mathf.Sin(t * 5 + i)));
    paint.GlowFlat(p, 22, Red, .3f * k); // 시안처럼 빛은 마름모 위에(가운데가 (113, 23, 38) 로 밝아짐)
   }
   paint.End();
  }
  static Vector2[] Diamond(Vector2 p, float s, float a) {
   var pts = new Vector2[4]; for (int i = 0; i < 4; i++) { float an = a + i * Mathf.PI / 2 + Mathf.PI / 4; pts[i] = p + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * s * 1.4142f; } return pts;
  }

  // 01_hide.js noise(): r 를 8×12 칸으로 나눠 칸마다 sin 으로 어두운 칸(.95) 또는 붉은 칸(.25~.65). open = 왼쪽부터 걷힌 비율, upto = 위에서부터 덮는 비율
  public static void Noise(FxPainter g, Rect r, float open, float t, float from = 0, float upto = 1) {
   const int cols = 8, rows = 12; float cw = r.width / cols, rh = r.height / rows; int tick = Mathf.FloorToInt(t * 12);
   for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++) {
    if (i / (float)cols < open) continue; float y = j / (float)rows; if (y < from - 1f / rows || y > upto) continue;
    float h = Mathf.Sin((i * 13 + j * 7) * 9.1f + tick) * .5f + .5f;
    float y0 = Mathf.Max(r.y + j * rh, r.y + from * r.height);
    g.FillRect(r.x + i * cw, y0, cw + .5f, r.y + (j + 1) * rh + .5f - y0, h > .55f ? new Color(Dark.r, Dark.g, Dark.b, .95f) : new Color(Red.r, Red.g, Red.b, .25f + .4f * h));
   }
  }

  // 01_hide.js noise() 끝: 노이즈 칸 너비가 100 px 이상이고 다 걷히지 않았으면 가운데 "ENCRYPTED"(255, 200, 205) .9 · 16 px
  public static readonly Color LabelColor = new Color(1, 200 / 255f, 205 / 255f);
  public static TextMeshProUGUI CreateLabel(Transform parent, TMP_FontAsset font) {
   var t = Ui.Text("암호화 글자", parent, 0, 0, 200, 24, "ENCRYPTED", font, 16, LabelColor); t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
   t.rectTransform.pivot = new Vector2(.5f, .5f); t.gameObject.SetActive(false); return t;
  }
  public static void PlaceLabel(TextMeshProUGUI t, Rect r, float open, float alpha) {
   if (!t) return; bool on = open < 1 && r.width >= 100 && r.height > 0 && alpha > 0; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); if (!on) return;
   t.rectTransform.anchoredPosition = new Vector2(r.center.x, -r.center.y); t.color = new Color(LabelColor.r, LabelColor.g, LabelColor.b, .9f * alpha);
  }

  // ③ 공개(복호화): from = 표식 자리. 1.3초 동안. delta = 재생 배속이 들어간 프레임 시간
  public static IEnumerator Decrypt(Transform parent, Sprite face, string name, Vector2 from, TMP_FontAsset font, System.Func<float> delta) {
   var root = Ui.Rect("상대 강화 카드 복호화", parent, 0, 0, 1920, 1080);
   Rect dock = CardTransferFx.DockRect;
   var img = Ui.Rect("공개 카드", root, from.x, from.y, 1, 1).gameObject.AddComponent<UnityEngine.UI.Image>(); img.sprite = face; img.raycastTarget = false;
   var g = FxPainter.Create("복호화 노이즈", root);
   var enc = CreateLabel(root, font);
   var label = Ui.Text("공개 이름", root, dock.center.x - 120, dock.y - 34, 240, 30, "", font, 22, Ui.Gold); label.alignment = TextAlignmentOptions.Center;
   const string junk = "#@%&$";
   for (float u = 0; u < 1.3f; u += delta()) {
    if (!root) yield break;
    float back = 1 - Mathf.Pow(1 - Mathf.Clamp01(u / .3f), 3), open = Mathf.Clamp01((u - .3f) / .6f), fade = 1 - Mathf.Clamp01((u - 1.2f) / .2f); // 11_hide2.js: STEP - .1 부터 .2 초 동안
    Rect small = new Rect(from.x - 23, from.y - 37, 46, 74);
    Rect r = new Rect(Vector2.Lerp(small.position, dock.position, back), Vector2.Lerp(small.size, dock.size, back));
    var rt = img.rectTransform; rt.anchoredPosition = new Vector2(r.x, -r.y); rt.sizeDelta = r.size; img.color = new Color(1, 1, 1, fade);
    g.Begin(); if (fade > 0) Noise(g, r, open, Time.unscaledTime); g.End(); g.color = new Color(1, 1, 1, fade); PlaceLabel(enc, r, open, fade);
    int n = Mathf.FloorToInt(open * name.Length); var sb = new System.Text.StringBuilder();
    for (int k = 0; k < name.Length; k++) sb.Append(k < n ? name[k] : junk[Mathf.FloorToInt(Time.unscaledTime * 30 + k) % 5]);
    label.text = sb.ToString(); label.color = new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, fade);
    yield return null;
   }
   if (root) Destroy(root.gameObject);
  }
 }
}
