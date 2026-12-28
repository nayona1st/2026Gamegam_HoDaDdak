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
            input.ActivateInputField();
        }

        private void Awake()
        {
            confirmButton.onClick.AddListener(Confirm);
            cancelButton.onClick.AddListener(() => gameObject.SetActive(false));
            input.onSubmit.AddListener(_ => Confirm());
        }

        private void Confirm()
        {
            var nickname = Nickname.Clean(input.text);
            if (nickname.Length == 0)
            {
                message.text = "닉네임을 입력해 주세요";
                input.ActivateInputField();
                return;
            }
            Nickname.Saved = nickname;
            gameObject.SetActive(false);
            confirmed?.Invoke();
        }
    }
}
