using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Сериализованные ссылки на элементы запечённого префаба VR_MenuCanvas.prefab.
    /// </summary>
    public class VRMenuBindings : MonoBehaviour
    {
        [Serializable]
        public struct BakedButtonSlot
        {
            public string id;
            public Button button;
            public RectTransform rt;
            public CurvedMenuImage bg;
            public CurvedMenuImage accentBar;
            public CurvedMenuImage borderTop;
            public CurvedMenuImage borderBot;
            public TextMeshProUGUI label;
            public string baseLabel;
            public bool isDanger;
            public GameObject panel;
        }

        public RectTransform panelRoot;
        public GameObject mainPanelGo;
        public GameObject settingsPanelGo;
        public GameObject debriefingPanelGo;
        public GameObject initPanelGo;

        public TextMeshProUGUI topBarStatus;
        public TextMeshProUGUI bottomHint;
        public TextMeshProUGUI briefingHeader;
        public TextMeshProUGUI briefingBody;
        public TextMeshProUGUI briefingMeta;

        public TextMeshProUGUI debriefTitle;
        public TextMeshProUGUI debriefStats;
        public TextMeshProUGUI debriefRank;
        public TextMeshProUGUI debriefRankNote;
        public CurvedMenuImage debriefBannerBg;

        public TextMeshProUGUI txtLiveMonitor;

        public TextMeshProUGUI initTitle;
        public TextMeshProUGUI initSubtitle;
        public TextMeshProUGUI initPercent;
        public TextMeshProUGUI initLog;
        public CurvedMenuImage initBarFill;

        public List<BakedButtonSlot> buttons = new List<BakedButtonSlot>();
    }
}
