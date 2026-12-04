using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.UI {
 // 14주차 확정(12-04, 조사_시안/2026-12-04_시안_14주차_빌드_3차.html "결과 C"): 동시 발동 결과를 오른쪽 상태 글 자리(1459, 795)에 두 줄로.
 //  사용자 원문 "발동 패이지때 결과를 조금만 더 보여주면 좋겠음". 판 위에는 아무것도 띄우지 않는다.
 //  첫 착탄 .4초 뒤 금색 "해결 결과"(15 px) + 편마다 한 줄(16 px, 나 = 하늘색, 상대 = 분홍), 한 줄 .3초에 타자, 둘째 줄은 .35초 늦게.
 //  그동안 상태 글(statusLabel)은 감춘다. 다음 턴 배너 전에 Close.
 public sealed class ResultLines : MonoBehaviour {
  static readonly Color Mine = new Color(140 / 255f, 230 / 255f, 1), Theirs = new Color(1, 140 / 255f, 155 / 255f);
  BattleController c; RectTransform root; TextMeshProUGUI head; readonly List<(TextMeshProUGUI t, string s)> rows = new List<(TextMeshProUGUI, string)>();
  float age = -1;
  // 첫 착탄부터 지난 시간(재생 배속 반영). 아직 안 떴으면 -1
  public float Age { get { return age; } }
  public bool Open { get { return root; } }

  // 결과 줄: 편마다 맞힌 서버를 모아 "CH 1·3 · 나 → 상대 · 피해 3 · 상대 서버 1개 파괴". 아무도 못 맞혔으면 한 줄
  public static List<(string s, Color c)> Lines(Battle state, Resolution report) {
   var list = new List<(string, Color)>();
   for (int owner = 0; owner < 2; owner++) {
    int target = 1 - owner, damage = 0, broken = 0; var lanes = new List<int>();
    for (int lane = 0; lane < 3; lane++) {
     int d = report.Before[target, lane] - state.Health[target, lane]; if (d <= 0) continue;
     damage += d; lanes.Add(lane + 1); if (state.Health[target, lane] <= 0) broken++;
    }
    if (damage == 0) continue;
    string who = owner == 0 ? "나 → 상대" : "상대 → 나", lost = owner == 0 ? "상대" : "내";
    string s = "CH " + string.Join("·", lanes) + " · " + who + " · 피해 " + damage;
    if (broken > 0) s += " · " + lost + " 서버 " + (broken == 1 && lanes.Count == 1 ? "" : broken + "개 ") + "파괴";
    list.Add((s, owner == 0 ? Mine : Theirs));
   }
   if (list.Count == 0) list.Add(("피해 없음 · 상쇄 또는 차단", new Color(.84f, .9f, .93f)));
   return list;
  }

  public void Initialize(BattleController controller) { c = controller; }

  // 첫 착탄 때 부른다(CombatPresentation.Landed). delay 뒤에 창이 뜬다
  public void Show(List<(string s, Color c)> lines, float delay = .4f) {
   Close(); age = 0;
   var parent = c.statusLabel ? c.statusLabel.transform.parent : c.game.transform;
   root = Ui.Rect("해결 결과", parent, 1459, 795, 287, 84); if (c.statusLabel) root.SetSiblingIndex(c.statusLabel.transform.GetSiblingIndex() + 1);
   head = Ui.Text("해결 결과 제목", root, 0, 0, 287, 20, "해결 결과", c.font, 15, Ui.Gold); head.alignment = TextAlignmentOptions.TopLeft; head.textWrappingMode = TextWrappingModes.NoWrap;
   rows.Clear();
   for (int i = 0; i < lines.Count && i < 2; i++) {
    var t = Ui.Text("해결 결과 줄 " + (i + 1), root, 0, 24 + i * 22, 287, 22, "", c.font, 16, lines[i].c);
    t.alignment = TextAlignmentOptions.TopLeft; t.textWrappingMode = TextWrappingModes.NoWrap; t.enableAutoSizing = true; t.fontSizeMin = 11; t.fontSizeMax = 16; t.overflowMode = TextOverflowModes.Ellipsis;
    rows.Add((t, lines[i].s));
   }
   foreach (var g in root.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
   root.gameObject.SetActive(false);
   StartCoroutine(Run(delay));
  }
  IEnumerator Run(float delay) {
   var mine = root;
   for (; ; ) {
    if (!mine || mine != root) yield break;
    age += Time.deltaTime * Mathf.Max(.1f, c.PlaybackSpeed);
    float u = age - delay;
    if (u >= 0) {
     if (!root.gameObject.activeSelf) { root.gameObject.SetActive(true); if (c.statusLabel) c.statusLabel.enabled = false; }
     for (int i = 0; i < rows.Count; i++) { var r = rows[i]; int n = Mathf.FloorToInt(Mathf.Clamp01((u - i * .35f) / .3f) * r.s.Length); string shown = r.s.Substring(0, n); if (r.t.text != shown) r.t.text = shown; }
    }
    yield return null;
   }
  }
  public void Close() {
   StopAllCoroutines(); age = -1;
   if (root) Destroy(root.gameObject); root = null; rows.Clear();
   if (c && c.statusLabel) c.statusLabel.enabled = true;
  }
  void OnDisable() { Close(); }
 }
}
