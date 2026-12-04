using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Breach.UI {
 // --week14-check <dir> 에서만 돈다. 14주차 확정 다섯 가지(12-04)를 1920x1080 으로 캡처해 시안과 나란히 본다.
 //  타이틀 두 망 조리개(맞닿음 · 열리는 중 · 대기 · 작은 글리치), 가운데 HUD(내 턴), 공격 카드를 들 때 잠금 + 효과 겉테(효과 다섯 개), 놓을 때 퍼지는 고리,
 //  상대 강화 카드 노이즈(이동 · 스캔) · 모서리 표식 두 개 · 복호화, 느린 착탄 + 해결 결과 두 줄.
 public sealed class Week14Check : MonoBehaviour {
  BattleController c; string dir; bool failed; readonly List<string> passed = new List<string>(), moments = new List<string>();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Boot() { if (Array.IndexOf(Environment.GetCommandLineArgs(), "--week14-check") >= 0) FindFirstObjectByType<BattleController>().gameObject.AddComponent<Week14Check>(); }
  IEnumerator Start() {
   var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "--week14-check"); if (at < 0 || at + 1 >= args.Length) yield break;
   dir = args[at + 1]; Directory.CreateDirectory(dir); Application.runInBackground = true; c = GetComponent<BattleController>();
   int keepPick = EffectPicker.Choice;

   // 1. 타이틀
   yield return null; var scope = FindFirstObjectByType<TitleScope>(); if (!scope) { Fail("TitleScope missing"); yield break; }
   foreach (var (name, time) in new[] { ("w14-01-title-contact", .68f), ("w14-02-title-opening", 1.6f), ("w14-03-title-logo", 3.2f) }) {
    yield return Await(() => c.titleScreen.IntroTime >= time, name); if (failed) yield break; moments.Add(name + " intro=" + c.titleScreen.IntroTime.ToString("0.000")); yield return Shot(name);
   }
   yield return Await(() => c.titleScreen.Ready, "title ready"); if (failed) yield break; yield return new WaitForSecondsRealtime(1.2f);
   moments.Add("title idle U=" + scope.U.ToString("0.000")); yield return Shot("w14-04-title-idle");
   yield return Await(() => scope.Kick, "title kick"); if (failed) yield break; moments.Add("title kick U=" + scope.U.ToString("0.000")); yield return Shot("w14-05-title-kick");
   passed.Add("title scope captured");

   // 2. 게임 시작 → 내 공격 턴 HUD
   c.animationSpeed = 4; c.startButton.onClick.Invoke();
   yield return Await(() => c.CanInput, "start"); if (failed) yield break; c.animationSpeed = 1; c.feedback.speed = 1;
   Fixture(0, 0); for (int i = 0; i < 3; i++) c.State.Hands[0].Add(Card.Inject); c.State.SaveAction(); c.Render(); yield return new WaitForSecondsRealtime(1f);
   yield return Shot("w14-06-hud-myturn");
   // 시안 대조: HUD 층만, 시계 2.5초(숨쉬기 1.0 = 가장 밝을 때) — 시안 3차 hudA 를 같은 시각에 찍은 것과 비교
   var hud = GetComponent<HudFx>(); yield return IsoShot("w14-iso-hud-2.5", GetField<RectTransform>(hud, "root"), () => SetField(hud, "clock", 2.5f - Time.unscaledDeltaTime));
   yield return IsoShot("w14-iso-hud-1.5", GetField<RectTransform>(hud, "root"), () => SetField(hud, "clock", 1.5f - Time.unscaledDeltaTime));
   passed.Add("hud captured");

   // 3. 들 때 잠금: 효과 다섯 개마다 CH 2 위로 끌어 .6초(잠금 닫힘) 캡처
   int[] picks = { ActivateFx.Now, ActivateFx.Glitch, ActivateFx.Hexes, ActivateFx.Stream, ActivateFx.Lockon }; string[] tags = { "lt", "gl", "hx", "ds", "lk" };
   for (int k = 0; k < picks.Length; k++) {
    EffectPicker.Choice = picks[k]; c.feedback.ForcePick(picks[k]);
    var held = c.HandViews[0]; var drag = new PointerEventData(EventSystem.current) { position = Center(held) };
    held.OnBeginDrag(drag); drag.position = Screen(1500, 560); held.OnDrag(drag); yield return new WaitForSecondsRealtime(.2f);
    drag.position = Screen(982, 600); held.OnDrag(drag); yield return new WaitForSecondsRealtime(k == 0 ? .2f : .9f);
    if (k == 0) { yield return Shot("w14-07-lock-closing"); yield return new WaitForSecondsRealtime(.7f); }
    if (!c.Dragging) { Fail("Drag did not start (" + tags[k] + ")"); yield break; }
    yield return Shot("w14-08-lock-" + tags[k]);
    // 시안 대조: 잠금 층만, 잠금 시계 2.9초(시안 4차 A 첫 반복 u 2.9 와 같은 고리 자리 · 깜빡임 1)
    { var drop = GetComponent<DropTargetFx>(); if (drop) yield return IsoShot("w14-iso-lock-" + tags[k], GetField<FxPainter>(drop, "under").transform, () => SetField(drop, "lockClock", 2.9f - Time.unscaledDeltaTime)); }
    if (k < picks.Length - 1) { drag.position = Screen(1500, 560); held.OnDrag(drag); held.OnEndDrag(drag); yield return Await(() => c.Settled, "drag return " + tags[k]); if (failed) yield break; }
    else { held.OnEndDrag(drag); yield return new WaitForSecondsRealtime(.15f); yield return Shot("w14-09-lock-release"); }
   }
   yield return Await(() => c.Settled, "inject played"); if (failed) yield break;
   EffectPicker.Choice = keepPick; passed.Add("lock captured x5 + release");

   // 4. 상대 강화 카드: 이동 · 스캔 노이즈 → 표식 두 개 → 복호화
   // 앞 장면에서 낸 코드 주입의 발동 효과(판 밖 어둡게)가 끝난 뒤에 찍는다 — 덮인 채 찍으면 소켓이 절반 밝기로 나온다(12-04 밝기 대조에서 찾음)
   yield return Await(() => !Find("카드 발동 - 판 밖 어둡게"), "activate fx end"); if (failed) yield break;
   Fixture(1, 0); c.State.SaveAction(); c.Render(); yield return null;
   var hidden = GetComponent<HiddenCards>(); if (!hidden) { Fail("HiddenCards missing"); yield break; } hidden.Clear();
   bool done = false; StartCoroutine(Run(c.feedback.Play(Card.Firewall, 1, new Vector2(300, 188), new Vector2(56.875f, 91), null, 1), () => done = true));
   yield return Await(() => c.feedback.Phase == "move" && c.feedback.Progress >= .5f, "enemy move"); if (failed) yield break; yield return Shot("w14-10-enemy-move");
   { var veilT = Find("암호화 노이즈"); if (veilT) yield return IsoShot("w14-iso-veil", veilT, null); }
   // 12-04 사용자 "설마카드를 보여주고 암호화 연출넣는건 아니지?" — 노이즈 칸은 반투명이라 밑에 앞면이 있으면 카드가 보인다. 날아가는 그림이 뒷면이어야 한다
   { var chipT = Find("사용 카드"); var chipImg = chipT ? chipT.GetComponent<UnityEngine.UI.Image>() : null; if (!chipImg || chipImg.sprite != c.feedback.backImage || chipImg.sprite == c.feedback.cardImages[(int)Card.Firewall]) { Fail("Enemy enhanced card flies face up (" + (chipImg && chipImg.sprite ? chipImg.sprite.name : "none") + ")"); yield break; } passed.Add("enemy enhanced card flies as its back"); }
   yield return Await(() => c.feedback.Phase == "fragment" && c.feedback.Progress >= .45f, "enemy scan"); if (failed) yield break; yield return Shot("w14-11-enemy-scan");
   yield return Await(() => done, "enemy play 1"); if (failed) yield break;
   done = false; StartCoroutine(Run(c.feedback.Play(Card.ZeroDay, 1, new Vector2(300, 188), new Vector2(56.875f, 91), null, 0), () => done = true));
   yield return Await(() => done, "enemy play 2"); if (failed) yield break; yield return new WaitForSecondsRealtime(.6f);
   if (hidden.Count != 2) { Fail("Markers " + hidden.Count + " (expected 2)"); yield break; }
   yield return Shot("w14-12-markers");
   done = false; StartCoroutine(Run(HiddenCards.Decrypt(c.fx, c.feedback.cardImages[(int)Card.Firewall], Cards.Names[(int)Card.Firewall], hidden.Take(), c.font, () => Time.deltaTime), () => done = true));
   yield return new WaitForSecondsRealtime(.15f); yield return Shot("w14-13-decrypt-back");
   yield return new WaitForSecondsRealtime(.45f); yield return Shot("w14-14-decrypt-open");
   yield return Await(() => done, "decrypt"); if (failed) yield break; hidden.Clear();
   passed.Add("enemy enhanced hidden: noise, 2 markers, decrypt");

   // 5. 느린 착탄 + 해결 결과: 내 CH1 1 단독(상대 CH1 피해 1), 상대 CH2 2 단독(내 CH2 파괴)
   Fixture(0, 2); c.State.Power[0, 0] = 1; c.State.Power[1, 1] = 2; c.State.Health[1, 0] = 2; c.State.Health[0, 1] = 1; c.Render();
   var report = c.State.Resolve(); c.Render();
   foreach (var server in c.servers) server.Render(report.Before[server.owner, server.channel], report.Packets.Where(p => p.Owner == server.owner && p.Start == server.channel).Select(p => p.Initial).FirstOrDefault());
   var results = GetComponent<ResultLines>(); var lines = ResultLines.Lines(c.State, report); moments.Add("result lines: " + string.Join(" | ", lines.Select(l => l.s)));
   if (lines.Count != 2 || !lines[0].s.Contains("피해 1") || !lines[1].s.Contains("내 서버 파괴")) { Fail("Result lines wrong: " + string.Join(" | ", lines.Select(l => l.s))); yield break; }
   var pres = c.presentation; Action landed = () => results.Show(lines); pres.Landed += landed;
   done = false; StartCoroutine(Run(pres.Play(report), () => done = true));
   yield return Await(() => pres.FirstLand >= 0 && pres.FlightTime >= pres.FirstLand + .25f, "land"); if (failed) yield break;
   moments.Add("land at flight " + pres.FirstLand.ToString("0.000")); yield return Shot("w14-15-land-slow");
   yield return Await(() => results.Age >= 1.2f, "result lines typed"); if (failed) yield break; yield return Shot("w14-16-result-lines");
   yield return Await(() => done, "resolve end"); if (failed) yield break; pres.Landed -= landed;
   moments.Add("result age at flight end " + results.Age.ToString("0.000")); yield return Shot("w14-17-after-flight"); results.Close();
   passed.Add("slow landing + result lines");

   File.WriteAllText(Path.Combine(dir, "week14-moments.txt"), string.Join("\n", moments));
   File.WriteAllText(Path.Combine(dir, "week14-result.txt"), "PASS: " + string.Join("; ", passed)); Application.Quit(0);
  }
  // 밝기 대조용: keep 층만 남기고(나머지는 CanvasGroup 알파 0, 스크립트는 그대로 돈다) 검정 바탕으로 찍는다. setTime 은 이번 프레임 그리기 전에 시계를 맞춘다
  IEnumerator IsoShot(string name, Transform keep, Action setTime) {
   var added = new List<CanvasGroup>(); var changed = new List<(CanvasGroup g, float a)>(); var graphics = new List<UnityEngine.UI.Graphic>();
   for (var t = keep; t && t.parent; t = t.parent) {
    for (int i = 0; i < t.parent.childCount; i++) {
     var s = t.parent.GetChild(i); if (s == t || !(s is RectTransform) || !s.gameObject.activeSelf) continue;
     var g = s.GetComponent<CanvasGroup>(); if (!g) { g = s.gameObject.AddComponent<CanvasGroup>(); added.Add(g); } else changed.Add((g, g.alpha)); g.alpha = 0;
    }
    var pg = t.parent.GetComponent<UnityEngine.UI.Graphic>(); if (pg && pg.enabled) { pg.enabled = false; graphics.Add(pg); }
   }
   var cam = Camera.main; var bg = cam.backgroundColor; var flags = cam.clearFlags; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
   setTime?.Invoke(); yield return Shot(name);
   cam.backgroundColor = bg; cam.clearFlags = flags;
   foreach (var g in added) if (g) DestroyImmediate(g); foreach (var (g, a) in changed) if (g) g.alpha = a; foreach (var g in graphics) if (g) g.enabled = true;
  }
  static Transform Find(string name) { foreach (var t in FindObjectsByType<RectTransform>(FindObjectsSortMode.None)) if (t.name == name && t.gameObject.activeInHierarchy) return t; return null; }
  static void SetField(object o, string field, float v) { o.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(o, v); }
  static T GetField<T>(object o, string field) { return (T)o.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o); }

  Vector2 Center(CardView v) { var r = (RectTransform)v.transform; return RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center)); }
  Vector2 Screen(float x, float y) { return RectTransformUtility.WorldToScreenPoint(null, c.stage.TransformPoint(new Vector3(x, -y, 0))); }
  void Fixture(int attacker, int phase) {
   var s = c.State; s.Attacker = attacker; s.Phase = phase; s.Winner = -1; s.DrawUsed = false; s.Hidden.Clear(); Array.Clear(s.Power, 0, 6); Array.Clear(s.Walls, 0, 3); Array.Clear(s.Pierce, 0, 6); Array.Clear(s.Zero, 0, 6);
   s.Hands[0].Clear(); s.Hands[1].Clear(); for (int i = 0; i < 3; i++) { s.Health[0, i] = s.Health[1, i] = 1; s.Rungs[i] = -1; s.RungOwners[i] = -1; s.RungRiders[i] = -1; }
  }
  IEnumerator Run(IEnumerator routine, Action done) { yield return routine; done(); }
  IEnumerator Await(Func<bool> test, string name) { float until = Time.realtimeSinceStartup + 40; while (!test() && Time.realtimeSinceStartup < until) yield return null; if (!test()) Fail("Timeout " + name + " (presentation " + c.presentation.Phase + ", card " + c.feedback.Phase + ")"); }
  IEnumerator Shot(string name) {
   yield return new WaitForEndOfFrame(); var canvas = c.stage.GetComponentInParent<Canvas>(); var camera = Camera.main; var texture = new RenderTexture(1920, 1080, 24); var mode = canvas.renderMode;
   canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1; camera.targetTexture = texture; Canvas.ForceUpdateCanvases(); camera.Render();
   var old = RenderTexture.active; RenderTexture.active = texture; var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(dir, name + ".png"), image.EncodeToPNG());
   RenderTexture.active = old; camera.targetTexture = null; canvas.renderMode = mode; Destroy(image); texture.Release(); Destroy(texture); yield return null;
  }
  void Fail(string message) { if (failed) return; failed = true; File.WriteAllText(Path.Combine(dir, "week14-moments.txt"), string.Join("\n", moments)); File.WriteAllText(Path.Combine(dir, "week14-result.txt"), "FAIL: " + message + " | passed: " + string.Join("; ", passed)); Application.Quit(1); }
 }
}
