using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 특성을 팔기 전에 묻는 창. 지금 상점에 나와 있는 특성은 팔아도 바로 다시 살 수 있으므로 묻지 않는다.
    /// </summary>
    public class SellPopup : MonoBehaviour
    {
        private static SellPopup open;

        private Image back, icon;
        private Text traitName, detail;
        private Text sellText;
        private Action confirmed;

        /// <summary>필요하면 묻고, 팔기로 하면 sell을 부른다.</summary>
        /// <param name="screen">창을 띄울 화면. 이 화면이 닫히면 창도 함께 닫힌다.</param>
        public static void Ask(Transform screen, EffectInfo trait, Action sell)
        {
            var stock = MatchManager.Instance.ShopStock;
            if (stock != null && stock.Contains(trait.Id))
            {
                sell();
                return;
            }
            var found = screen.Find("SellPopup");
            var popup = found != null ? found.GetComponent<SellPopup>() : Build(screen);
            popup.Show(trait, sell);
        }

        /// <summary>열려 있으면 닫고 true를 돌려준다. ESC를 눌렀을 때 쓴다.</summary>
        public static bool Cancel()
        {
            if (open == null) return false;
            open.Close();
            return true;
        }

        private static SellPopup Build(Transform screen)
        {
            var area = PixelUI.NewRect("SellPopup", screen, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            var popup = area.gameObject.AddComponent<SellPopup>();
            PixelUI.NewBackdrop(area, popup.Close);
            var panel = PixelUI.NewImage("Panel", area, Vector2.zero, new Vector2(800f, 560f), PixelUI.Frame).transform;
            PixelUI.NewText("Title", panel, new Vector2(0f, 212f), new Vector2(720f, 72f), "이 특성을 팔까요?", 60);
            PixelUI.NewImage("IconFrame", panel, new Vector2(-248f, 32f), Vector2.one * 208f, null).color = PickColors.Line;
            popup.back = PixelUI.NewImage("IconBack", panel, new Vector2(-248f, 32f), Vector2.one * 200f, null);
            popup.icon = PixelUI.NewImage("Icon", panel, new Vector2(-248f, 32f), Vector2.one * 128f, null);
            popup.icon.type = Image.Type.Simple;
            popup.icon.preserveAspect = true;
            popup.traitName = Line(panel, 100f, 56f, 48);
            popup.traitName.gameObject.AddComponent<PixelFitText>().MaxSize = 48;
            popup.detail = Line(panel, -4f, 124f, 24);
            PixelUI.NewText("Warning", panel, new Vector2(0f, -112f), new Vector2(720f, 32f), "지금 상점에 없는 특성이라 바로 다시 살 수 없어요", 24).color = PickColors.Bad;
            PixelUI.NewButton(panel, new Vector2(-168f, -196f), new Vector2(312f, 96f), "취소", PixelUI.Gray, popup.Close);
            popup.sellText = PixelUI.NewButton(panel, new Vector2(168f, -196f), new Vector2(312f, 96f), "", PixelUI.Green, popup.Confirm).GetComponentInChildren<Text>();
            return popup;
        }

        private static Text Line(Transform panel, float y, float height, int size)
        {
            var text = PixelUI.NewText("Text", panel, new Vector2(108f, y), new Vector2(456f, height), "", size);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private void Show(EffectInfo trait, Action sell)
        {
            confirmed = sell;
            traitName.text = trait.Short;
            detail.text = trait.Description;
            back.color = TraitIcons.BackOf(trait);
            TraitIcons.Set(icon, trait, Vector2.one * 200f);
            sellText.text = $"판매 +{trait.Cost}";
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            open = this;
            GameSound.Play("Ui_Open");
        }

        private void Confirm()
        {
            var sell = confirmed;
            Close();
            sell?.Invoke();
        }

        private void Close()
        {
            confirmed = null;
            gameObject.SetActive(false);
        }

        // 준비가 끝나거나 방에서 나가 화면이 닫힐 때도 정리한다.
        private void OnDisable()
        {
            if (open == this) open = null;
        }
    }
}
