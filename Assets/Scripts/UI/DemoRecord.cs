using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace Breach.UI {
 // --demo-record <dir> --ffmpeg <ffmpeg.exe> 에서만 돈다(게임 동작은 바꾸지 않는다). 기말 시연 영상용(12-04 본인 지시 "녹화모드로 해서 만든거 하나하나 다 영상으로").
 // 연출 시계가 실제 시간(unscaledDeltaTime)이라 고정 시계로는 못 찍는다(12-04 시험: captureFramerate 를 걸어도 unscaled 는 실제 시간).
 // 그래서 게임은 실제 속도로 돌리고, 화면을 비동기로 읽어(AsyncGPUReadback) 1/30초 칸마다 한 장을 ffmpeg 표준입력으로 넘긴다.
 // 한 칸을 놓치면 앞 화면을 한 번 더 넣어 시간이 밀리지 않게 한다(놓친 수는 기록에 남긴다).
 // 한 판을 세 라운드로 정해 두고 그대로 친다: 내 손은 끌기 입력을 흉내 내고, 상대는 봇 대신 정한 카드를 낸다(BotFlow 와 같은 순서를 여기서 밟는다).
 // 장면마다 시작 · 끝 시각을 marks.txt 에 남기고, 자르기와 자막은 _도구/시연영상/ 에서 한다. 계획: 2학기/프로젝트/게임디자인씽킹/계획/시연영상_계획.md.
 [DefaultExecutionOrder(10000)]
 public sealed class DemoRecord : MonoBehaviour {
  BattleController c; string dir, ffmpeg; bool forceHold; readonly List<string> marks = new List<string>(), notes = new List<string>();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Boot() { var a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "--demo-record") >= 0 || Array.IndexOf(a, "--demo-probe") >= 0) FindFirstObjectByType<BattleController>().gameObject.AddComponent<DemoRecord>(); }
  static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
  IEnumerator Start() {
   c = GetComponent<BattleController>(); Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; ffmpeg = Arg("--ffmpeg");
   if (Arg("--demo-probe") != null) { dir = Arg("--demo-probe"); Directory.CreateDirectory(dir); yield return Probe(); Application.Quit(0); yield break; }
   dir = Arg("--demo-record"); Directory.CreateDirectory(dir); int keepPick = EffectPicker.Choice;
   // 12-07 5분 판: --hold-scale 로 장면 사이 멈춤을 늘려 해설을 배속 없이 읽을 틈을 둔다. --demo-defeat 는 패배 장면만 따로 찍는다
   if (Arg("--hold-scale") != null) holdScale = float.Parse(Arg("--hold-scale"), System.Globalization.CultureInfo.InvariantCulture);
   StartRecording(Path.Combine(dir, "take.mp4")); StartCoroutine(Watchdog());
   IEnumerator script = Array.IndexOf(Environment.GetCommandLineArgs(), "--demo-defeat") >= 0 ? DefeatScript() : Script(); bool ok = true;
   while (true) { object cur; try { if (!script.MoveNext()) break; cur = script.Current; } catch (Exception e) { notes.Add("EXCEPTION " + e); ok = false; break; } yield return cur; }
   yield return StopRecording(); EffectPicker.Choice = keepPick;
   File.WriteAllText(Path.Combine(dir, "marks.txt"), string.Join("\n", marks));
   File.WriteAllText(Path.Combine(dir, "result.txt"), (ok ? "DONE" : "FAIL") + "\nslots " + slots + " captured " + captured + " repeated " + repeated + "\n" + string.Join("\n", notes));
   Application.Quit(ok ? 0 : 1);
  }

  // ---- 장면 ----
  IEnumerator Script() {
   // 1 타이틀: 켜지는 순간부터 조리개 입장, 대기 글리치
   Mark("title", true); yield return Until(() => c.titleScreen.Ready, "title ready"); yield return Hold(2.2f); Mark("title", false);
   // 1-2 타이틀 메뉴: 플레이 방법 · 환경 설정 창
   Mark("menu", true); c.titleScreen.ShowHelp(); yield return Hold(2.6f); c.titleScreen.CloseModal(); yield return Hold(.5f); c.titleScreen.ShowSettings(); yield return Hold(2.2f); c.titleScreen.CloseModal(); yield return Hold(.6f); Mark("menu", false);
   // 2 시작: 덮개가 걷히고 판이 켜지며 첫 손패
   Mark("start", true); c.startButton.onClick.Invoke(); yield return Until(() => c.CanInput, "start"); yield return Hold(.8f); Mark("start", false);

   // ---- 1라운드: 내 공격 턴 ----
   // 공격력은 미리 넣지 않는다(12-04 본인: "왜 1이 처음부터 장전되있음? 이거 오해 불러오는거 아님?") — 판은 빈 채로 시작하고, 카드를 놓아 장전한다
   Fixture(0); var s = c.State;
   s.Hands[0].AddRange(new[] { Card.Inject, Card.Inject, Card.Buffer, Card.Overflow, Card.Firewall }); s.Hands[1].AddRange(new[] { Card.Inject, Card.Reroute, Card.Inject, Card.Buffer });
   Commit(); yield return Hold(1.5f);
   // 3 판: 사다리 3채널, 양쪽 서버, 가운데 HUD
   Mark("board", true); yield return Hold(5f); Mark("board", false);
   // 손패에 마우스를 올리면 카드가 올라온다(서버 길 미리 보기는 카드를 놓아 장전한 뒤 "path" 에서)
   Mark("hover", true); for (int k = 0; k < 3; k++) { c.HandViews[k].OnPointerEnter(null); yield return Hold(.6f); c.HandViews[k].OnPointerExit(null); }
   yield return Hold(.3f); Mark("hover", false);
   // 5 카드 확대: 강화 카드(버퍼 오버플로) → 용어에 마우스를 올리면 풀이가 켜짐
   Mark("zoom", true); CardZoom.ForcePointer = new Vector2(1700, 1000); c.OpenZoom(3); yield return Hold(1.8f); CardZoom.ForcePointer = new Vector2(1530, 260); yield return Hold(1.6f); CardZoom.ForcePointer = null; c.zoom.Close(); yield return Hold(.8f); Mark("zoom", false);
   if (c.zoom.Hovered >= 0) notes.Add("zoom hovered stayed");
   // 6 덱 보기: 열기 → 한 장 넘기기 → 닫기
   Mark("deck", true); c.OpenDeck(); yield return Hold(2.2f); c.deck.Wheel(1); yield return Hold(1.6f); c.deck.ClickAt(new Vector2(960, 140)); yield return Until(() => !c.deck.IsOpen, "deck close"); yield return Hold(.5f); Mark("deck", false);
   // 7 · 8 · 9 카드 들기(잠금) → CH3 에 놓기 → 소켓 스캔 → 판에 +1
   EffectPicker.Choice = ActivateFx.Lockon;
   Mark("hold", true); var d = Begin(Card.Inject); yield return Move(d, Stage(1500, 560), .5f); yield return Move(d, Stage(702, 600), .7f); yield return Hold(.5f); yield return Move(d, Stage(1262, 600), .9f); yield return Hold(1.3f); Mark("hold", false);
   Mark("drop", true); d.view.OnEndDrag(d.e); yield return Until(() => c.feedback.Phase == "fragment" || c.feedback.Phase == "", "scan"); yield return Until(() => c.Settled, "inject 1 settled"); yield return Hold(.8f); Mark("drop", false);
   // 방금 장전한 CH3 서버에 마우스를 올리면 그 공격이 지나갈 길을 미리 본다
   var sv = FindObjectsByType<ServerView>(FindObjectsSortMode.None).FirstOrDefault(v => v.owner == 0 && v.channel == 2);
   Mark("path", true); if (sv) { sv.OnPointerEnter(null); yield return Hold(1.8f); sv.OnPointerExit(null); } else notes.Add("server view not found"); yield return Hold(.3f); Mark("path", false);
   // 방화벽 들기: 판이 어두워지고 놓을 채널에 금색 차단선 → 판 밖에 놓아 손패로 돌려보냄(이번 판에서는 쓰지 않음)
   Mark("firewall", true); d = Begin(Card.Firewall); Vector2 home = d.e.position; yield return Move(d, Stage(982, 600), .9f); yield return Hold(1.6f); yield return Move(d, Stage(422, 600), .7f); yield return Hold(1f); yield return Move(d, home, .6f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "firewall back"); yield return Hold(.5f); Mark("firewall", false);
   // 11 버퍼 오버플로(내 강화 카드는 낸 순간 연출): 4장 → 손패 5장 상한을 넘친 카드는 회로선으로 분해, MY HAND 막대가 참
   Mark("overflow", true); d = Begin(Card.Overflow); yield return Move(d, Stage(337, 499), .8f); yield return Hold(.3f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "overflow settled"); yield return Hold(1.6f); Mark("overflow", false);
   // 같은 턴의 버퍼 적재는 잠김: 소켓에 대면 ERROR 로 튕겨 돌아옴
   Mark("buffer", true); d = Begin(Card.Buffer); yield return Move(d, Stage(337, 499), .8f); yield return Hold(.4f); d.view.OnEndDrag(d.e); yield return Hold(.6f); yield return Until(() => c.Settled, "buffer back"); yield return Hold(1.2f); Mark("buffer", false);
   // 12 효과 고르기: 여섯 칸에 올려 미리 보고 글리치를 고른 뒤 코드 주입 → 글리치 효과
   var picker = FindFirstObjectByType<EffectPicker>();
   Mark("effect", true); for (int i = 0; i < 6; i++) { picker.Enter(i); yield return Hold(.7f); picker.Exit(i); } picker.Click(1); yield return Hold(.6f);
   d = Begin(Card.Inject); yield return Move(d, Stage(702, 600), 1f); yield return Hold(.4f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "glitch inject"); yield return Until(() => !ActivateFx.Running, "glitch end"); yield return Hold(.6f); Mark("effect", false);
   // 13 행동 취소: 방금 낸 코드 주입을 되돌림
   Mark("undo", true); yield return Hold(.5f); c.undoButton.onClick.Invoke(); yield return Hold(2.5f); Mark("undo", false);
   EffectPicker.Choice = ActivateFx.Lockon;
   // 같은 채널에 한 장 더: 되돌린 코드 주입을 CH3 에 놓아 공격력이 쌓이는 것(1 → 2)을 보인다. 1라운드 힘겨루기(내 2 : 상대 1)가 여기서 나온다
   Mark("stack", true); d = Begin(Card.Inject); yield return Move(d, Stage(1262, 600), .9f); yield return Hold(.3f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "stack settled"); yield return Hold(1f); Mark("stack", false);
   // 12-07 5분 판: CH1 에도 코드 주입 1 → 상대도 CH1 에 1 을 내서 같은 힘끼리 둘 다 사라지는 충돌을 1라운드에 보인다
   s = c.State; if (!s.Hands[0].Contains(Card.Inject)) { if (s.Hands[0].Count >= 5) s.Hands[0][s.Hands[0].Count - 1] = Card.Inject; else s.Hands[0].Add(Card.Inject); Commit(); yield return Hold(.4f); }
   EffectPicker.Choice = ActivateFx.Hexes;
   Mark("equal", true); d = Begin(Card.Inject); yield return Move(d, Stage(702, 600), .9f); yield return Hold(.3f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "equal settled"); yield return Hold(1f); Mark("equal", false);
   EffectPicker.Choice = ActivateFx.Lockon;
   // 상대 방어 턴: 코드 주입 CH3 · CH1 (방어 턴 행동은 발동 때까지 비공개)
   Mark("turn1", true); yield return EndMyAction(); Mark("turn1", false);
   // 24 배속: 상대가 카드를 내는 동안 누르고 있기(4배)
   holdEnemyMove = true; Mark("enemydef", true); yield return EnemyTurn((Card.Inject, 2), (Card.Inject, 0)); Mark("enemydef", false);
   // 1라운드 발동: 힘겨루기(내 2 : 상대 1) → 이긴 탄을 따라가는 카메라 · 느린 착탄 → 결과 두 줄 → 상대 CH3 서버 파괴 → 2라운드 드로우
   // (EnemyTurn 안에서 ResolveRound 까지 간다 — 표시는 Resolve* 표식)

   // ---- 2라운드: 상대 공격 턴 ----
   yield return Until(() => c.CanInput || (c.State.Actor == 1 && c.State.Phase == 0), "round 2"); yield return Hold(.4f);
   s = c.State; s.Hands[1].Clear(); s.Hands[1].AddRange(new[] { Card.Inject, Card.Firewall, Card.ZeroDay, Card.Buffer }); s.Health[0, 0] = 2;
   Commit(); yield return Hold(.6f);
   Mark("enemyatk", true); yield return EnemyTurn((Card.Inject, 0), (Card.Firewall, 0), (Card.ZeroDay, 1)); Mark("enemyatk", false);
   // 내 방어 턴: CH1 · CH2 코드 주입
   s = c.State; s.Hands[0].Clear(); s.Hands[0].AddRange(new[] { Card.Inject, Card.Inject, Card.Reroute }); Commit(); yield return Hold(.5f);
   Mark("mydef", true);
   EffectPicker.Choice = ActivateFx.Hexes; d = Begin(Card.Inject); yield return Move(d, Stage(702, 600), .9f); yield return Hold(.3f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "def 1");
   EffectPicker.Choice = ActivateFx.Stream; d = Begin(Card.Inject); yield return Move(d, Stage(982, 600), .9f); yield return Hold(.3f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "def 2"); yield return Hold(.5f);
   Mark("mydef", false);
   // 2라운드 발동: 방화벽 · 제로데이 복호화 → 방화벽 문 → 제로데이 통과 → 내 서버 파괴
   yield return EndMyAction();

   // ---- 3라운드: 내 공격 턴 ----
   yield return Until(() => c.CanInput, "round 3"); yield return Hold(.6f);
   // 25 일시정지 메뉴
   var pause = c.pause; pause.ForcePointer = new Vector2(100, 1000);
   Mark("pause", true); pause.Open(); yield return Hold(1.6f); pause.ForcePointer = new Vector2(960, 587.5f); yield return null; pause.Click(); pause.ForcePointer = new Vector2(100, 1000); yield return Hold(2.4f);
   { float keepVol = BgmPlayer.Master; for (float t = 0; t <= 1; t += Time.unscaledDeltaTime / .9f) { pause.ForcePointer = new Vector2(1145 + 400 * Mathf.Lerp(keepVol, .6f, t * t * (3 - 2 * t)), 730); pause.DragSound(false); yield return null; } yield return Hold(.6f);
     for (float t = 0; t <= 1; t += Time.unscaledDeltaTime / .7f) { pause.ForcePointer = new Vector2(1145 + 400 * Mathf.Lerp(.6f, keepVol, t * t * (3 - 2 * t)), 730); pause.DragSound(false); yield return null; } BgmPlayer.SetMaster(keepVol); yield return Hold(.4f); }
   pause.ForcePointer = new Vector2(1100, 865); yield return null; pause.Click(); pause.ForcePointer = new Vector2(100, 1000); yield return Hold(1.4f);
   pause.ForcePointer = new Vector2(960, 502.5f); yield return null; pause.Click(); pause.ForcePointer = null; yield return Until(() => !pause.IsOpen, "pause close"); yield return Hold(.5f); Mark("pause", false);
   // 10 라우팅 변경: CH2-CH3 사이 2단에 가로선(나만 탐) → 내 CH3 공격이 CH2 로 꺾인다
   s = c.State; s.Hands[0].Clear(); s.Hands[0].AddRange(new[] { Card.Reroute, Card.ZeroDay, Card.Inject }); for (int ch = 0; ch < 3; ch++) s.Health[1, ch] = ch == 2 ? 0 : 1; Commit(); yield return Hold(.6f);
   Mark("reroute", true); d = Begin(Card.Reroute); yield return Move(d, Stage(1122, 497), 1.1f); yield return Hold(.5f); d.view.OnEndDrag(d.e); yield return Until(() => c.BridgeOpen, "bridge"); yield return Hold(1.6f);
   c.PickBridge(Battle.Mine); yield return Until(() => c.Settled, "reroute settled"); yield return Hold(1f); Mark("reroute", false);
   Mark("final", true);
   // 내 제로데이: 낸 순간 연출, 판정은 동시 발동 때(공개 → 금색, 상쇄되지 않음)
   EffectPicker.Choice = ActivateFx.Lockon; d = Begin(Card.ZeroDay); yield return Move(d, Stage(702, 600), .8f); yield return Hold(.5f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "final 1");
   EffectPicker.Choice = ActivateFx.Now; d = Begin(Card.Inject); yield return Move(d, Stage(1262, 600), .8f); d.view.OnEndDrag(d.e); yield return Until(() => c.Settled, "final 2"); yield return Hold(.4f);
   yield return EndMyAction(); Mark("final", false);
   Mark("enemypass", true); yield return EnemyTurn(); Mark("enemypass", false);
   // 26 결과 화면 → 27 다시 보기
   yield return Until(() => c.result.activeSelf, "result"); Mark("result", true); yield return Hold(3.6f);
   foreach (var b in new[] { c.retryButton, c.Sequences.ReplayButton }) { var fx = b.GetComponent<ResultButtonFx>(); if (!fx) continue; fx.ForceOver = true; yield return Hold(1f); fx.ForceOver = false; }
   yield return Hold(.4f); Mark("result", false);
   Mark("replay", true); c.Sequences.ReplayButton.onClick.Invoke(); yield return Hold(5.5f);
   var rv = c.Sequences.Replay; if (rv != null) { rv.Go(rv.Count - 4); yield return Hold(4.5f); } else notes.Add("replay view missing");
   Mark("replay", false);
   notes.Add("winner " + c.State.Winner + " round " + c.State.Round + " health me " + c.State.Health[0, 0] + c.State.Health[0, 1] + c.State.Health[0, 2] + " enemy " + c.State.Health[1, 0] + c.State.Health[1, 1] + c.State.Health[1, 2]);
  }
  bool holdAfterReveal, holdEnemyMove;
  // 12-07 5분 판: 패배 장면(패배 BGM)만 따로 찍는다. 상대가 세 채널을 모두 공격하고 우리는 막지 않는다
  IEnumerator DefeatScript() {
   yield return Until(() => c.titleScreen.Ready, "title ready"); yield return Hold(.5f);
   c.startButton.onClick.Invoke(); yield return Until(() => c.CanInput, "start"); yield return Hold(.5f);
   Fixture(1); var s = c.State; s.Hands[1].AddRange(new[] { Card.Inject, Card.Inject, Card.Inject, Card.Buffer }); s.Hands[0].AddRange(new[] { Card.Buffer, Card.Reroute, Card.Buffer });
   Commit(); yield return Hold(1f);
   Mark("lose_atk", true); yield return EnemyTurn((Card.Inject, 0), (Card.Inject, 1), (Card.Inject, 2)); yield return Hold(1f); Mark("lose_atk", false);
   Mark("lose_resolve", true); yield return EndMyAction(); Mark("lose_resolve", false);
   yield return Until(() => c.result.activeSelf, "defeat result"); Mark("lose_result", true); yield return Hold(9f); Mark("lose_result", false);
   notes.Add("winner " + c.State.Winner);
  }
  // 안쪽 코루틴이 예외로 멈추면 바깥은 영영 기다린다 — 7분이 지나면 녹화를 닫고 끝낸다
  IEnumerator Watchdog() { yield return new WaitForSecondsRealtime(420); if (!recording) yield break; notes.Add("WATCHDOG at " + marks.LastOrDefault()); yield return StopRecording(); File.WriteAllText(Path.Combine(dir, "marks.txt"), string.Join("\n", marks)); File.WriteAllText(Path.Combine(dir, "result.txt"), "FAIL\n" + string.Join("\n", notes)); Application.Quit(1); }

  // ---- 턴 흐름(BattleController.Advance / BotFlow 와 같은 순서, 봇 대신 정한 카드) ----
  static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
  IEnumerator Call(string name, params object[] a) { var m = typeof(BattleController).GetMethod(name, NP, null, a.Select(x => x.GetType()).ToArray(), null); return (IEnumerator)m.Invoke(c, a); }
  void CallV(string name) { typeof(BattleController).GetMethod(name, NP, null, Type.EmptyTypes, null).Invoke(c, null); }
  T Get<T>(string f) { return (T)typeof(BattleController).GetField(f, NP).GetValue(c); }
  void Set(string f, object v) { typeof(BattleController).GetField(f, NP).SetValue(c, v); }
  IEnumerator EndMyAction() {
   Set("busy", true); c.RefreshTargets(); while (Get<int>("pendingFx") > 0) yield return null;
   c.State.EndAction(); CallV("CapturePublic");
   if (c.State.Phase == 2) yield return Resolve(true); else yield return Call("TurnFeedback");
   Set("busy", false); ((System.Collections.IList)Get<object>("undoLogMarks")).Clear(); c.Render();
  }
  IEnumerator EnemyTurn(params (Card card, int target)[] moves) {
   Set("busy", true); c.Render(); yield return Call("Wait", .55f);
   foreach (var m in moves) {
    int idx = c.State.Hands[1].IndexOf(m.card); if (idx < 0) { c.State.Hands[1].Add(m.card); idx = c.State.Hands[1].Count - 1; }
    if (!c.State.CanPlay(1, idx, m.target)) notes.Add("enemy cannot play " + m.card + " -> " + m.target);
    if (holdEnemyMove) { forceHold = true; Mark("hold", true); }
    yield return Call("Play", 1, idx, m.target); if (holdEnemyMove) { forceHold = false; holdEnemyMove = false; Mark("hold", false); } Set("busy", true); c.RefreshTargets(); yield return Call("Wait", .2f);
   }
   c.State.EndAction(); CallV("CapturePublic");
   var log = (List<string>)Get<object>("deferredLog"); foreach (string e in log) typeof(BattleController).GetMethod("Note", NP).Invoke(c, new object[] { e }); log.Clear();
   yield return Call("TurnFeedback");
   var effects = (System.Collections.IList)Get<object>("deferredEffects"); if (effects.Count > 0) notes.Add("deferred effects " + effects.Count + " (not replayed)"); effects.Clear();
   if (c.State.Phase == 2) yield return Resolve(false);
   Set("busy", false); ((System.Collections.IList)Get<object>("undoLogMarks")).Clear(); c.Render();
  }
  // ResolveRound 를 돌리고, 따로 띄운 감시 코루틴이 탄이 날기 시작하는 순간에 표식(필요하면 3초 누르고 있기)을 남긴다.
  // ResolveRound 는 비행을 안쪽 코루틴으로 넘기므로 바깥 루프에서는 그 순간을 못 본다
  IEnumerator Resolve(bool showTurn) {
   int round = c.State.Round; Mark("resolve" + round, true); bool done = false; StartCoroutine(FlightWatch(round, () => done));
   yield return Call("ResolveRound", showTurn); done = true;
   forceHold = false; holdAfterReveal = false; Mark("resolve" + round, false);
  }
  IEnumerator FlightWatch(int round, Func<bool> done) {
   while (!done() && c.presentation.Phase != "charge" && c.presentation.Phase != "flight") yield return null; if (done()) yield break;
   Mark("flight" + round, true); if (!holdAfterReveal) yield break;
   forceHold = true; float until = Time.unscaledTime + 3f; while (!done() && Time.unscaledTime < until) yield return null; forceHold = false; Mark("hold" + round, false);
  }
  void Update() { if (forceHold && c) Set("holding", true); }

  // ---- 판 준비 ----
  void Fixture(int attacker) {
   var s = c.State; s.Attacker = attacker; s.Phase = 0; s.Winner = -1; s.DrawUsed = false; s.Hidden.Clear(); Array.Clear(s.Power, 0, 6); Array.Clear(s.Walls, 0, 3); Array.Clear(s.Pierce, 0, 6); Array.Clear(s.Zero, 0, 6);
   s.Hands[0].Clear(); s.Hands[1].Clear(); for (int i = 0; i < 3; i++) { s.Health[0, i] = s.Health[1, i] = 1; s.Rungs[i] = -1; s.RungOwners[i] = -1; s.RungRiders[i] = -1; }
   var hidden = GetComponent<HiddenCards>(); if (hidden) hidden.Clear();
  }
  void Commit() { c.State.SaveAction(); CallV("CapturePublic"); Set("publicHandCount", c.State.Hands[1].Count); c.Render(); }

  // ---- 끌기 흉내 ----
  sealed class DragState { public CardView view; public PointerEventData e; }
  DragState Begin(Card card) {
   int i = -1; for (int k = 0; k < c.HandViews.Count; k++) if (c.HandViews[k] && c.HandViews[k].card == card) { i = k; break; }
   if (i < 0) { notes.Add("card not in hand: " + card); throw new Exception("card not in hand: " + card); }
   var v = c.HandViews[i]; var e = new PointerEventData(EventSystem.current) { position = Center(v) }; v.OnBeginDrag(e); return new DragState { view = v, e = e };
  }
  IEnumerator Move(DragState d, Vector2 to, float seconds) {
   Vector2 from = d.e.position; for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds) { float k = t * t * (3 - 2 * t); d.e.position = Vector2.Lerp(from, to, k); d.view.OnDrag(d.e); yield return null; }
   d.e.position = to; d.view.OnDrag(d.e);
  }
  Vector2 Center(CardView v) { var r = (RectTransform)v.transform; return RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center)); }
  Vector2 Stage(float x, float y) { return RectTransformUtility.WorldToScreenPoint(null, c.stage.TransformPoint(new Vector3(x, -y, 0))); }
  float holdScale = 1f;
  IEnumerator Hold(float seconds) { yield return new WaitForSecondsRealtime(seconds * holdScale); }
  IEnumerator Until(Func<bool> test, string name) { float until = Time.realtimeSinceStartup + 40; while (!test() && Time.realtimeSinceStartup < until) yield return null; if (!test()) { notes.Add("timeout " + name); throw new Exception("timeout " + name); } }
  void Mark(string name, bool start) { marks.Add(name + (start ? " start " : " end ") + (Time.unscaledTime - recStart).ToString("0.000")); }

  IEnumerator Probe() {
   var lines = new List<string> { "screen " + Screen.width + "x" + Screen.height };
   float t0 = Time.unscaledTime; int f0 = Time.frameCount; while (Time.unscaledTime - t0 < 3) yield return null;
   lines.Add("fps without recording " + ((Time.frameCount - f0) / (Time.unscaledTime - t0)).ToString("0.0"));
   StartRecording(Path.Combine(dir, "probe.mp4"));
   t0 = Time.unscaledTime; f0 = Time.frameCount; while (Time.unscaledTime - t0 < 6) yield return null;
   lines.Add("fps while recording " + ((Time.frameCount - f0) / (Time.unscaledTime - t0)).ToString("0.0"));
   yield return StopRecording();
   lines.Add("slots " + slots + " captured " + captured + " repeated " + repeated);
   File.WriteAllText(Path.Combine(dir, "probe.txt"), string.Join("\n", lines));
  }

  // ---- 녹화 ----
  RenderTexture rt; bool recording; float recStart; int nextSlot, slots, captured, repeated, pending;
  readonly Queue<(int count, byte[] px)> work = new Queue<(int, byte[])>(); Thread writer; volatile bool writerStop; System.Diagnostics.Process proc;
  void StartRecording(string mp4) {
   int w = Screen.width, h = Screen.height; rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
   var psi = new System.Diagnostics.ProcessStartInfo(ffmpeg, "-y -loglevel error -f rawvideo -pix_fmt rgba -s " + w + "x" + h + " -r 30 -i - -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p \"" + mp4 + "\"") { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
   proc = System.Diagnostics.Process.Start(psi); recStart = Time.unscaledTime; nextSlot = 0; slots = captured = repeated = 0; recording = true;
   writerStop = false; writer = new Thread(WriteLoop) { IsBackground = true }; writer.Start(); StartCoroutine(Capture());
  }
  IEnumerator StopRecording() { recording = false; while (pending > 0) yield return null; writerStop = true; writer.Join(); proc.StandardInput.BaseStream.Close(); proc.WaitForExit(); rt.Release(); }
  IEnumerator Capture() {
   var eof = new WaitForEndOfFrame();
   while (recording) {
    yield return eof;
    int due = Mathf.FloorToInt((Time.unscaledTime - recStart) * 30); if (due < nextSlot) continue;
    int count = due - nextSlot + 1; nextSlot = due + 1; slots += count; captured++; repeated += count - 1;
    ScreenCapture.CaptureScreenshotIntoRenderTexture(rt); pending++;
    AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, req => { pending--; if (req.hasError) return; var data = req.GetData<byte>().ToArray(); lock (work) work.Enqueue((count, data)); });
   }
  }
  void WriteLoop() {
   var stdin = proc.StandardInput.BaseStream; byte[] last = null;
   while (true) {
    (int count, byte[] px) item; bool has;
    lock (work) { has = work.Count > 0; item = has ? work.Dequeue() : default; }
    if (!has) { if (writerStop) return; Thread.Sleep(1); continue; }
    for (int k = 0; k < item.count - 1; k++) stdin.Write(last ?? item.px, 0, item.px.Length);
    stdin.Write(item.px, 0, item.px.Length); last = item.px;
   }
  }
 }
}
