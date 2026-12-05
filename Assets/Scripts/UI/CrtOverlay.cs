using UnityEngine;
using UnityEngine.UI;
namespace Breach.UI {
 public sealed class CrtOverlay:MonoBehaviour {
  public Shader shader;
  [Range(0,1)]public float strength=.45f;
  public float Burst {get;private set;}
  Material runtimeMaterial;
  void Awake(){var image=GetComponent<RawImage>();image.raycastTarget=false;runtimeMaterial=new Material(shader);runtimeMaterial.SetFloat("_Strength",strength);image.material=runtimeMaterial;AddBrighten();}
  // 2026-12-05 user picked brightness mockup D: a full-screen layer drawn just before this overlay multiplies the screen by 1.25
  Material brightenMaterial;
  void AddBrighten(){var shader=Resources.Load<Shader>("UIBrighten");if(!shader)return;var self=(RectTransform)transform;var rect=new GameObject("화면 밝기",typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(self.parent,false);rect.anchorMin=self.anchorMin;rect.anchorMax=self.anchorMax;rect.pivot=self.pivot;rect.anchoredPosition=self.anchoredPosition;rect.sizeDelta=self.sizeDelta;rect.SetSiblingIndex(self.GetSiblingIndex());var raw=rect.gameObject.AddComponent<RawImage>();raw.raycastTarget=false;brightenMaterial=new Material(shader);raw.material=brightenMaterial;}
  public void SetBurst(float value){Burst=Mathf.Clamp01(value);if(runtimeMaterial)runtimeMaterial.SetFloat("_Burst",Burst);}
  void OnDisable(){SetBurst(0);}
  void OnDestroy(){if(runtimeMaterial)Destroy(runtimeMaterial);if(brightenMaterial)Destroy(brightenMaterial);}
 }
}
