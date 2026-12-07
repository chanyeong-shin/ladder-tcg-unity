using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Breach.UI
{
    // HTML B at its native 1280 x 720. The canvas scales the whole composition.
    public sealed class TitleBScreen : MonoBehaviour
    {
        BattleController c; TitleBBackdrop backdrop, glitchFx; RectTransform root, art, logoRect; TMP_Text ghostC, ghostR; CanvasGroup ghost; TitleScope scope;
        readonly List<Button> menu = new List<Button>();
        readonly List<MenuSignal> signals = new List<MenuSignal>();
        MenuSignalNoise menuNoise;
        CanvasGroup logo, menuGroup; GameObject modal; Coroutine intro;
        int focused; bool ready; float elapsed;
        public bool ModalOpen => modal && modal.activeSelf;
        public bool Ready => ready;
        public float IntroTime => elapsed;
        public float IntroPlaybackSpeed {get;set;}=1;
        public bool MenuSignalAtRest => signals.TrueForAll(s=>s.AtRest)&&menuNoise.TimeValue<0;
        public Button[] Menus => menu.ToArray();
        public void Initialize(BattleController controller)
        {
            c=controller;
            if(c.title) { c.title.SetActive(false); Destroy(c.title); }
            if(c.loading) { c.loading.SetActive(false); Destroy(c.loading); c.loading=null; }
            root=Ui.Rect("메인 - 타이틀 B",c.stage,0,0,1280,720);root.localScale=Vector3.one*1.5f;c.title=root.gameObject;
            art=Ui.Rect("B 배경 - 충돌과 회로",root,0,0,1280,720);
            backdrop=art.gameObject.AddComponent<TitleBBackdrop>();backdrop.raycastTarget=false;
            // 14주차 확정(12-04): 두 망 조리개 조준경(비네트 · 조리개 · 눈금 · 격자 · 숫자 · 메뉴 고리)을 바탕과 로고 사이에
            scope=TitleScope.Create(this,root,c.titleFont?c.titleFont:c.font);
            var text=Ui.Rect("B 중앙 로고",root,0,0,1280,720);logo=text.gameObject.AddComponent<CanvasGroup>();logo.blocksRaycasts=false;
            Label(text,"BREACH",198,145,135,8,new Color(.945f,.969f,1),true);
            Label(text,"PROTOCOL",328,80,59,20,new Color(.74f,.81f,.86f),true);
            // 6차 E(12-04): 문구를 조준경 위쪽 눈금에 가리지 않게 조준경 안 BREACH 바로 위로(1920 기준 y 250 · 16 px = 1280 기준 가운데 166.7 · 10.7 px)
            Label(text,"TWO NETWORKS. ONE SURVIVOR.",155,24,10.7f,3.8f,new Color(.66f,.82f,.86f),true);
            Label(text,"침투 프로토콜",403,36,20,0,new Color(.76f,.85f,.89f));logoRect=text;
            // #logoGhost: cyan/red BREACH copies pulled apart for 0.18 s when the title lands (HTML tab 1).
            var ghosts=Ui.Rect("B 로고 잔상",root,0,0,1280,720);ghost=ghosts.gameObject.AddComponent<CanvasGroup>();ghost.blocksRaycasts=false;ghost.alpha=0;
            ghostC=Label(ghosts,"BREACH",198,145,135,8,new Color(.341f,.863f,.957f),true);ghostR=Label(ghosts,"BREACH",198,145,135,8,new Color(1,.322f,.42f),true);
            // #glitch sits above the logo in the SVG, so it is a second graphic layer here.
            var glitchRect=Ui.Rect("B 지직임",root,0,0,1280,720);glitchFx=glitchRect.gameObject.AddComponent<TitleBBackdrop>();glitchFx.GlitchOnly=true;glitchFx.raycastTarget=false;
            var menus=Ui.Rect("메뉴 - 세로 한 줄",root,0,0,1280,720);menuGroup=menus.gameObject.AddComponent<CanvasGroup>();
            string[] names={"침투 개시","플레이 방법","환경 설정","종료"};
            for(int i=0;i<4;i++)menu.Add(TextButton(menus,names[i],480+i*46,20));
            c.startButton=menu[0];var primary=menu[0].colors;primary.normalColor=primary.disabledColor=Ui.Cyan;menu[0].colors=primary;
            foreach(var button in menu){var signal=button.gameObject.AddComponent<MenuSignal>();signal.Initialize(button.GetComponent<TMP_Text>());signals.Add(signal);}
            menuNoise=Ui.Rect("메뉴 신호 잡음",menus,460,480,360,172).gameObject.AddComponent<MenuSignalNoise>();menuNoise.raycastTarget=false;
            menu[1].onClick.AddListener(ShowHelp);menu[2].onClick.AddListener(ShowSettings);menu[3].onClick.AddListener(Application.Quit);
            for(int i=0;i<4;i++){var nav=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=menu[(i+3)%4],selectOnDown=menu[(i+1)%4]};menu[i].navigation=nav;}
            root.SetSiblingIndex(c.result.transform.GetSiblingIndex());
            if(System.Array.FindIndex(System.Environment.GetCommandLineArgs(),a=>a.EndsWith("-check")||a=="--smoke-dir")<0 && PlayerPrefs.HasKey("WindowWidth")) {
                int width=PlayerPrefs.GetInt("WindowWidth",1600);if(width!=1280&&width!=1600&&width!=1920)width=1600;
                Screen.SetResolution(width,width*9/16,PlayerPrefs.GetInt("Fullscreen",Screen.fullScreen?1:0)==1);
            }
        }
        TMP_Text Label(Transform parent,string value,float y,float h,float size,float spacing,Color color,bool latin=false)
        {
            var t=Ui.Text(value,parent,100,y,1080,h,value,latin&&c.titleFont?c.titleFont:c.font,size,color);
            t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;
            // TMP spacing is in hundredths of the current em, whereas SVG uses px.
            t.characterSpacing=spacing*100/size;return t;
        }
        Button TextButton(Transform parent,string value,float y,float size)
        {
            var t=Ui.Text(value,parent,460,y,360,34,value,c.font,size,Color.white);t.alignment=TextAlignmentOptions.Center;t.raycastTarget=true;
            var button=t.gameObject.AddComponent<Button>();button.targetGraphic=t;
            var colors=button.colors;colors.normalColor=new Color(.68f,.81f,.85f);colors.highlightedColor=Color.white;colors.selectedColor=Color.white;colors.pressedColor=Ui.Gold;colors.disabledColor=colors.normalColor;colors.fadeDuration=.15f;button.colors=colors;
            // No ButtonFeedback: that component deliberately creates a border for HUD buttons.
            return button;
        }
        public void Show()
        {
            FinishIntro();if(modal)modal.SetActive(false);root.gameObject.SetActive(true);ready=false;focused=0;
            intro=StartCoroutine(Animate());
        }
        IEnumerator Animate()
        {
            menuGroup.interactable=false;menuGroup.blocksRaycasts=false;
            menuGroup.alpha=1;
            for(elapsed=0;elapsed<4.6f;elapsed+=Time.unscaledDeltaTime*IntroPlaybackSpeed)
            {
                backdrop.TimeValue=glitchFx.TimeValue=elapsed;backdrop.SetVerticesDirty();glitchFx.SetVerticesDirty();
                // Logo: opacity ease((t-2.9)/0.75), scale 1.06 -> 1 around (640,330); ghosts 2.90-3.08 s at 0.7.
                float l=1-Mathf.Pow(1-Mathf.Clamp01((elapsed-2.9f)/.75f),3),sc=1+(1-l)*.06f;int tick=Mathf.FloorToInt(elapsed*24);
                logo.alpha=l;logoRect.localScale=Vector3.one*sc;logoRect.anchoredPosition=new Vector2(640*(1-sc),-330*(1-sc));
                ghost.alpha=elapsed>2.9f&&elapsed<3.08f?.7f:0;
                ghostC.rectTransform.anchoredPosition=new Vector2(100-8-TitleBBackdrop.Rnd(tick,13)*10,-198);ghostR.rectTransform.anchoredPosition=new Vector2(100+8+TitleBBackdrop.Rnd(tick,14)*10,-198);
                for(int i=0;i<signals.Count;i++)signals[i].SetTime(elapsed-3.7f-i*.07f,i);
                menuNoise.TimeValue=elapsed-3.7f;menuNoise.SetVerticesDirty();
                yield return null;
            }
            intro=null;FinishIntro();
        }
        public void FinishIntro()
        {
            if(intro!=null){StopCoroutine(intro);intro=null;}if(!root)return;
            elapsed=4.6f;backdrop.TimeValue=glitchFx.TimeValue=4.6f;backdrop.SetVerticesDirty();glitchFx.SetVerticesDirty();art.anchoredPosition=Vector2.zero;logoRect.localScale=Vector3.one;logoRect.anchoredPosition=Vector2.zero;ghost.alpha=0;
            logo.alpha=menuGroup.alpha=1;menuGroup.interactable=menuGroup.blocksRaycasts=true;ready=true;
            for(int i=0;i<signals.Count;i++)signals[i].SetTime(1,i);
            menuNoise.TimeValue=-1;menuNoise.SetVerticesDirty();
        }
        public void HandleKeys()
        {
            if(Input.GetKeyDown(KeyCode.Escape)){if(ModalOpen)CloseModal();else if(!ready)FinishIntro();return;}
            if(!ready){if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Space))FinishIntro();return;}
            // EventSystem handles submit/navigation after focus is set. Only bootstrap focus here.
            if(!ModalOpen && !EventSystem.current.currentSelectedGameObject && (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.UpArrow)))
                EventSystem.current.SetSelectedGameObject(menu[focused].gameObject);
        }
        RectTransform OpenModal(string title)
        {
            if(modal)Destroy(modal);var panel=Ui.Box("메인 - "+title,root,250,130,780,475,new Color(.025f,.045f,.065f,.99f));panel.raycastTarget=true;modal=panel.gameObject;
            Ui.Box("모달 상단 구분",panel.transform,32,30,716,2,Ui.Cyan);
            var head=Ui.Text("제목",panel.transform,32,48,716,45,title,c.font,28,Color.white);head.alignment=TextAlignmentOptions.Center;
            menuGroup.interactable=false;menuGroup.blocksRaycasts=false;
            return panel.rectTransform;
        }
        Button ModalButton(Transform parent,string text,float y,UnityEngine.Events.UnityAction action)
        {
            var b=TextButton(parent,text,y,20);((RectTransform)b.transform).anchoredPosition=new Vector2(210,-y);b.onClick.AddListener(action);return b;
        }
        public void CloseModal(){if(modal)modal.SetActive(false);menuGroup.interactable=menuGroup.blocksRaycasts=true;EventSystem.current.SetSelectedGameObject(menu[focused].gameObject);}
        public void ShowHelp()
        {
            focused=1;var panel=OpenModal("플레이 방법");
            var body=Ui.Text("플레이 설명",panel,45,118,690,255,"1. 카드를 선택한 뒤 서버·가로 연결 칸을 누르거나 끌어 놓습니다.\n2. 코드 주입은 장전, 라우팅 변경은 가로줄 설치·제거입니다.\n3. 버퍼는 카드를 뽑습니다. 강화 카드는 전투 때 공개됩니다.\n4. 행동 종료 후 양쪽 패킷이 사다리를 따라 이동합니다.\n5. 상대 서버 3개를 모두 파괴하면 승리합니다.\n\n같은 턴의 행동 취소가 가능합니다. 카드 효과는 카드 설명을 확인하세요.",c.font,18,new Color(.78f,.85f,.9f));body.lineSpacing=12;
            var close=ModalButton(panel,"돌아가기",410,CloseModal);EventSystem.current.SetSelectedGameObject(close.gameObject);
        }
        public void ShowSettings()
        {
            focused=2;var panel=OpenModal("환경 설정");
            Button display=null;display=ModalButton(panel,Screen.fullScreen?"전체 화면 → 창 모드":"창 모드 → 전체 화면",140,()=>{bool full=!Screen.fullScreen;Screen.fullScreen=full;PlayerPrefs.SetInt("Fullscreen",full?1:0);if(!PlayerPrefs.HasKey("WindowWidth"))PlayerPrefs.SetInt("WindowWidth",1600);PlayerPrefs.Save();display.GetComponent<TMP_Text>().text=full?"전체 화면 → 창 모드":"창 모드 → 전체 화면";});
            int[] widths={1280,1600,1920};for(int i=0;i<3;i++){int width=widths[i];ModalButton(panel,width+" × "+(width*9/16),205+i*48,()=>{Screen.SetResolution(width,width*9/16,Screen.fullScreen);PlayerPrefs.SetInt("WindowWidth",width);PlayerPrefs.SetInt("Fullscreen",Screen.fullScreen?1:0);PlayerPrefs.Save();});}
            // 12-07 소리 막대: 끌거나 누르면 바로 바뀐다(키보드 좌우도 됨)
            var soundLabel=Ui.Text("소리 글",panel,170,349,70,34,"소리",c.font,20,new Color(.68f,.81f,.85f));soundLabel.alignment=TextAlignmentOptions.Right;
            var bar=Ui.Rect("소리 막대",panel,262,349,260,34);var hit=bar.gameObject.AddComponent<Image>();hit.color=Color.clear;
            Ui.Box("막대 바탕",bar,0,15,260,4,new Color(.25f,.35f,.4f));var fillArea=Ui.Rect("채움 칸",bar,0,15,260,4);var fill=Ui.Box("채움",fillArea,0,0,0,0,Ui.Cyan);
            var handleArea=Ui.Rect("손잡이 칸",bar,0,0,260,34);var handle=Ui.Box("손잡이",handleArea,0,0,10,-8,Color.white);handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.anchoredPosition=Vector2.zero;
            // 12-07 Slider 는 손잡이 · 채움을 칸 높이로 세로로 늘린다(앵커 y 0~1). 높이는 sizeDelta 로 칸보다 얼마나 작은지만 준다: 손잡이 34-8=26, 채움 칸 4 그대로(전에는 60 · 8로 늘어남)
            var soundValue=Ui.Text("소리 값",panel,540,349,80,34,BgmPlayer.Percent(BgmPlayer.Master),c.font,20,new Color(.68f,.81f,.85f));soundValue.alignment=TextAlignmentOptions.Left;
            var slider=bar.gameObject.AddComponent<Slider>();slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.direction=Slider.Direction.LeftToRight;slider.minValue=0;slider.maxValue=1;
            slider.SetValueWithoutNotify(BgmPlayer.Master);slider.onValueChanged.AddListener(v=>{BgmPlayer.SetMaster(v);soundValue.text=BgmPlayer.Percent(v);});
            ModalButton(panel,"돌아가기",410,CloseModal);EventSystem.current.SetSelectedGameObject(display.gameObject);
        }
        // 대기 때 4초마다 .15초 작은 글리치: 조리개가 어긋나고(TitleScope) 로고 청록·적 잔상이 다시 나온다(5차 E)
        void Update()
        {
            if(!ready||!scope||!root||!root.gameObject.activeInHierarchy)return;
            bool kick=scope.Kick;ghost.alpha=kick?.6f:0;if(!kick)return;int tick=Mathf.FloorToInt(Time.unscaledTime*24);
            ghostC.rectTransform.anchoredPosition=new Vector2(100-8-TitleBBackdrop.Rnd(tick,13)*10,-198);ghostR.rectTransform.anchoredPosition=new Vector2(100+8+TitleBBackdrop.Rnd(tick,14)*10,-198);
        }
        void OnDestroy(){if(intro!=null)StopCoroutine(intro);}
    }
}
