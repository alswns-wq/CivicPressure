using System;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // .NET 3.5 in this project resolves "Action" to a generic type, so the notice buttons use their own delegate.
    internal delegate void NoticeAction();

    // Update notice and difficulty warning on the same paper as the folding inbox. Replaces the game's ExceptionPanel,
    // whose warning icon made the notice look like an error.
    internal sealed class NoticePanel : UIPanel
    {
        private const float Width = 440;

        internal static void Open(string title, string message)
        {
            Ask(title, message, null, null, null, null);
        }

        // Two-button variant (difficulty 5 warning): confirm runs accept, everything else runs cancel.
        internal static void Ask(string title, string message, string acceptText, string cancelText, NoticeAction accept, NoticeAction cancel)
        {
            UIView view = UIView.GetAView();
            if (view == null) { if (accept != null) accept(); return; }
            NoticePanel old = view.FindUIComponent<NoticePanel>("CivicPressureNotice");
            if (old != null) old.Close();
            NoticePanel panel = (NoticePanel)view.AddUIComponent(typeof(NoticePanel));
            panel.onAccept = accept; panel.onCancel = cancel;
            panel.Build(view, title, message, acceptText, cancelText);
        }

        private NoticeAction onAccept, onCancel;
        private bool decided;

        private void Build(UIView view, string title, string message, string acceptText, string cancelText)
        {
            name = "CivicPressureNotice";
            Paper.Scale = Paper.FitScale; Paper.LanguageChanged();
            bool two = cancelText != null;
            const float inside = Width - 18 - 40;
            // Long warnings (difficulty 5) use a smaller size before the window would leave the screen.
            float px = 14, bodyHeight, titleHeight = Paper.Measure(title, inside, 21, Paper.Bold).y;
            while ((bodyHeight = Paper.Measure(message, inside, px, 0).y) > Paper.ViewSize.y / Paper.Scale - 190 - titleHeight && px > 9) px -= .5f;
            float tagEnd, top = 13 + titleHeight + 7;
            UIPanel sheet = Paper.Board(this, Width, 36 + top + bodyHeight + 76, two ? Paper.Red : Paper.Slate, Edition.ModName, out tagEnd);
            Paper.Text(sheet, title, 20, 13, inside, 21, two ? Paper.Red : Paper.Ink, Paper.Bold);
            Paper.Fill(sheet, 20, top - 3, inside, 2, Paper.Ink);
            Paper.Text(sheet, message, 20, top + 8, inside, px, Paper.Ink, 0);
            float row = top + bodyHeight + 20;
            if (two)
            {
                Paper.Button(sheet, cancelText, 20, row, inside / 2 - 3, 35, "b", delegate { Decide(false); });
                Paper.Button(sheet, acceptText, 23 + inside / 2, row, inside / 2 - 3, 35, "go", delegate { Decide(true); });
            }
            else Paper.Button(sheet, L.T("확인"), 20, row, inside, 35, "go", delegate { Decide(true); });
            Center();
            eventKeyDown += delegate(UIComponent component, UIKeyEventParameter key)
            {
                if (key.used || (key.keycode != KeyCode.Escape && key.keycode != KeyCode.Return)) return;
                key.Use(); Decide(key.keycode == KeyCode.Return);
            };
            UIView.PushModal(this);
            BringToFront();
            Focus();
        }

        // Stays in the middle when the resolution changes while it is open.
        private Vector2 centredFor;
        private void Center()
        {
            centredFor = Paper.ViewSize;
            relativePosition = new Vector3(Mathf.Round((centredFor.x - width) / 2), Mathf.Round((centredFor.y - height) / 2));
        }
        public override void Update() { base.Update(); if (centredFor != Paper.ViewSize) Center(); }

        // Closing the window any other way counts as cancelling.
        private void Decide(bool accepted)
        {
            if (decided) { Close(); return; }
            decided = true;
            NoticeAction run = accepted ? onAccept : onCancel;
            Close();
            try { if (run != null) run(); }
            catch (Exception error) { Debug.LogWarning("[CivicPressure] Notice action: " + error.Message); }
        }

        private void Close()
        {
            try { if (UIView.GetModalComponent() == this) UIView.PopModal(); }
            catch (Exception error) { Debug.LogWarning("[CivicPressure] Notice close: " + error.Message); }
            UnityEngine.Object.Destroy(gameObject);
        }
    }
}
