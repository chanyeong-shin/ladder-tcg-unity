using UnityEngine;

namespace Breach.UI {
 // 12-05 본인 지시 "Unity 게임에 넣기": BGM 4곡(본인이 YuE2 로 만든 루프, Resources/Audio/BP_*_loop.ogg).
 //  타이틀 화면 = title, 전투 = battle, 결과 화면 = victory(내가 이김) / defeat(짐 · 동시 전멸).
 //  화면 상태를 매 프레임 보고 곡을 고르므로 BattleController 흐름은 건드리지 않는다. 곡이 바뀔 때 .6초 동안 엇갈려 줄이고 키운다.
 //  곡 출처: YuE2 3B 로컬 생성 + 연주곡 로라 + ntc-ai house 슬라이더 로라(CC BY-NC 4.0). 비상업(과제 · 시연)에만 쓴다.
 //  씬에 AudioListener 가 없어서(소리를 쓴 적이 없음) 없으면 하나 붙인다.
 public sealed class BgmPlayer : MonoBehaviour {
  const float Fade = .6f;
  static readonly string[] Names = { "BP_title_loop", "BP_battle_loop", "BP_victory_loop", "BP_defeat_loop" };
  static readonly float[] Volume = { .55f, .38f, .5f, .5f };
  BattleController c; readonly AudioClip[] clips = new AudioClip[4]; AudioSource[] src; int current = -1, active;

  // 12-07 본인 *"소리 조절도 설정에 있어야 할거같은데"*, *"소리는 드래그로 상세조절이면좋겠다"*: 타이틀 환경 설정과 ESC 환경 설정에 소리 막대(0~100%, 끌어서 조절).
  //  게임 소리는 BGM 뿐이라 AudioListener.volume(전체 소리)로 조절하고 PlayerPrefs "Volume" 에 남긴다. 100% = 지금까지의 소리.
  public static float Master { get { return Mathf.Clamp01(PlayerPrefs.GetFloat("Volume", 1f)); } }
  public static void SetMaster(float v, bool save = true) { v = Mathf.Clamp01(v); AudioListener.volume = v; PlayerPrefs.SetFloat("Volume", v); if (save) PlayerPrefs.Save(); }
  public static string Percent(float v) { return Mathf.RoundToInt(Mathf.Clamp01(v) * 100) + "%"; }

  public void Initialize(BattleController controller) {
   c = controller;
   AudioListener.volume = Master;
   for (int i = 0; i < Names.Length; i++) clips[i] = Resources.Load<AudioClip>("Audio/" + Names[i]);
   if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
   src = new AudioSource[2];
   for (int i = 0; i < 2; i++) { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.volume = 0; s.spatialBlend = 0; src[i] = s; }
  }

  int Wanted() {
   if (c.title && c.title.activeSelf) return 0;
   if (c.result && c.result.activeSelf) return c.State != null && c.State.Winner == 0 ? 2 : 3;
   if (c.game && c.game.activeSelf) return 1;
   return current;
  }

  void Update() {
   if (c == null) return;
   int want = Wanted();
   if (want >= 0 && want != current && clips[want] != null) {
    current = want; active = 1 - active;
    var s = src[active]; s.clip = clips[want]; s.time = 0; s.volume = 0; s.Play(); Debug.Log("BGM " + Names[want]);
   }
   float step = Time.unscaledDeltaTime / Fade;
   for (int i = 0; i < 2; i++) {
    var s = src[i]; float target = i == active && current >= 0 ? Volume[current] : 0;
    s.volume = Mathf.MoveTowards(s.volume, target, step * Mathf.Max(target, Volume[Mathf.Max(0, current)]));
    if (i != active && s.isPlaying && s.volume <= 0) s.Stop();
   }
  }
 }
}
