using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
namespace Breach.UI {
 public sealed class CardView:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerClickHandler,IBeginDragHandler,IDragHandler,IEndDragHandler {
  public Card card;[System.NonSerialized]public BattleController controller;[System.NonSerialized]public int index;bool dragging;Vector2 grabLocal;PointerEventData pointer;int previewTarget=-1;float lift=1,over;GameObject injectBadge,bufferLockBadge;
  public void SetInjectEffect(bool enabled){if(enabled&&card!=Card.Inject&&!injectBadge){var badge=Ui.Rect("기본 코드 주입 배지",transform,68,8,50,15);var bg=badge.gameObject.AddComponent<Image>();bg.color=new Color(.015f,.12f,.16f,.96f);bg.raycastTarget=false;var label=Ui.Text("주입 모드",badge,0,0,50,15,"INJECT",controller?controller.font:null,7,Ui.Cyan);label.alignment=TextAlignmentOptions.Center;label.textWrappingMode=TextWrappingModes.NoWrap;injectBadge=badge.gameObject;}if(injectBadge)injectBadge.SetActive(enabled&&card!=Card.Inject);}
  public void SetBufferInjectLocked(bool locked){if(locked&&!bufferLockBadge){var badge=Ui.Rect("Inject 전환 잠금 배지",transform,4,8,58,15);var bg=badge.gameObject.AddComponent<Image>();bg.color=new Color(.15f,.1f,.025f,.96f);bg.raycastTarget=false;var label=Ui.Text("전환 잠금",badge,0,0,58,15,"주입 잠금",controller?controller.font:null,6.5f,new Color32(255,196,56,255));label.alignment=TextAlignmentOptions.Center;label.textWrappingMode=TextWrappingModes.NoWrap;bufferLockBadge=badge.gameObject;}if(bufferLockBadge)bufferLockBadge.SetActive(locked);}
  public void OnPointerEnter(PointerEventData e){if(controller&&!dragging)controller.Hover(index);}
  public void OnPointerExit(PointerEventData e){if(controller&&!dragging)controller.Hover(-1);}
  // Right-click switches between the card's own effect and basic code injection; double-click still opens its details.
  public void OnPointerClick(PointerEventData e){if(!controller||dragging)return;if(e.button==PointerEventData.InputButton.Right){controller.ToggleInjectMode(index);return;}if(e.button==PointerEventData.InputButton.Left&&e.clickCount>=2)controller.OpenZoom(index);}
  public void OnBeginDrag(PointerEventData e){if(e.button!=PointerEventData.InputButton.Left||!controller||!controller.CanInput)return;RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera,out grabLocal);lift=transform.localScale.x;over=0;dragging=true;controller.BeginDrag(this);OnDrag(e);}
  public void OnDrag(PointerEventData e){if(!dragging)return;pointer=e;Place();int target=controller.AmmoDropTarget(e.position);if(target!=previewTarget){previewTarget=target;if(target>=0)controller.Preview(target,false);else controller.ClearPreview();}}
  // Week 12 item 8 (08_drag.js "small"): over the board the card shrinks to .6x (scale 1 - .4 over); week 13 (05_drop.js mkMix: card a .75) opacity 1 - .25 over (was 40%);
  // On the board the size is the HTML's (.6 x 126 = 75.6 px wide); off the board the card keeps Unity's 1.6x lift (the HTML drags at 1x).
  // 'over' eases in .12 s (08_drag.js "half": "0.12초에 걸쳐"). The lift to the hover size (1.6x) is unchanged.
  void Update(){if(!dragging)return;lift=Mathf.MoveTowards(lift,1.6f,Time.unscaledDeltaTime*4);bool onBoard=pointer!=null&&controller.OverBoard(pointer.position);over=Mathf.MoveTowards(over,onBoard?1:0,Time.unscaledDeltaTime/.12f);transform.localScale=Vector3.one*Mathf.Lerp(lift,1-.4f*1,over);var group=GetComponent<CanvasGroup>();if(group)group.alpha=1-.25f*over;Place();}
  public float DragOver{get{return over;}}
  void Place(){if(pointer==null)return;Vector2 p;RectTransformUtility.ScreenPointToLocalPointInRectangle(controller.stage,pointer.position,pointer.pressEventCamera,out p);((RectTransform)transform).anchoredPosition=p-grabLocal*transform.localScale.x;}
  public void OnEndDrag(PointerEventData e){if(!dragging)return;dragging=false;previewTarget=-1;over=0;var group=GetComponent<CanvasGroup>();if(group){group.alpha=1;group.blocksRaycasts=true;}controller.Drop(e.position);}
 }
}
