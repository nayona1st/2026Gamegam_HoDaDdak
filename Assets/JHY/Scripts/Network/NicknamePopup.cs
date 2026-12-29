using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>방에 들어가기 전에 닉네임을 묻는 창.</summary>
    public class NicknamePopup : MonoBehaviour
    {
        [SerializeField] private InputField input;
        [SerializeField] private Text message;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

        private Action confirmed;

        /// <summary>창을 연다. 닉네임을 적고 확인하면 저장한 뒤 onConfirm을 부른다.</summary>
        public void Open(Action onConfirm)
        {
            confirmed = onConfirm;
            input.characterLimit = Nickname.MaxLength;
            input.text = Nickname.Saved;
            message.text = $"최대 {Nickname.MaxLength}글자";
            gameObject.SetActive(true);
            GameSound.Play("Ui_Open");
            input.ActivateInputField();
        }

        private void Awake()
        {
            confirmButton.onClick.AddListener(Confirm);

            // 다른 창과 같은 그림을 입힌다.
            var panel = confirmButton.transform.parent.GetComponent<Image>();
            panel.sprite = PixelUI.Frame;
            panel.type = Image.Type.Sliced;
            panel.color = Color.white;
            panel.rectTransform.sizeDelta = new Vector2(752f, 512f);
            transform.Find("Frame").gameObject.SetActive(false);
            panel.transform.Find("Title").GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 176f);
            message.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            PixelUI.Restyle(input, panel.transform, new Vector2(0f, 48f), new Vector2(576f, 96f));
            PixelUI.Restyle(cancelButton, PixelUI.Gray, "취소", new Vector2(-152f, -152f), new Vector2(272f, 96f));
            PixelUI.Restyle(confirmButton, PixelUI.Green, "확인", new Vector2(152f, -152f), new Vector2(272f, 96f));
            cancelButton.onClick.AddListener(() => gameObject.SetActive(false));
            input.onSubmit.AddListener(_ => Confirm());
        }

        private void Confirm()
        {
            var nickname = Nickname.Clean(input.text);
            if (nickname.Length == 0)
            {
                message.text = "닉네임을 입력해 주세요";
                GameSound.Play("Ui_Error");
                input.ActivateInputField();
                return;
            }
            Nickname.Saved = nickname;
            gameObject.SetActive(false);
            confirmed?.Invoke();
        }
    }
}
