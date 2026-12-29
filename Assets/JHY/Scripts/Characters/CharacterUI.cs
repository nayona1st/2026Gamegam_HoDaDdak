using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>경기를 시작하기 전 첫 정비에서 캐릭터를 고르는 화면. 고른 것은 다음에 켜도 기억한다.</summary>
    public class CharacterUI : MonoBehaviour
    {
        [Tooltip("캐릭터 수만큼 복사해서 쓰는 카드.")]
        [SerializeField] private CharacterCard template;
        [SerializeField] private Button closeButton;

        private readonly List<CharacterCard> cards = new List<CharacterCard>();
        private MatchManager match;

        private void Awake()
        {
            match = MatchManager.Instance;
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            for (var i = 0; i < CharacterDatabase.Count; i++)
            {
                var index = i;
                var card = Instantiate(template, template.transform.parent);
                card.gameObject.SetActive(true);
                card.SetUp(i, () => Pick(index));
                cards.Add(card);
            }
        }

        private void OnEnable() => Refresh();

        private void Pick(int index)
        {
            var build = match.MyBuild;
            build.Character = (byte)index;
            build.Skin = CharacterSkins.Get(index);
            match.MyBuild = build;
            CharacterDatabase.Saved = build.Character;
            Refresh();
        }

        private void Refresh()
        {
            for (var i = 0; i < cards.Count; i++) cards[i].Show(i, match.LocalSlot, i == match.MyBuild.Character);
        }
    }
}
