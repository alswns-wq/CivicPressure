using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // Every sheet of the folding inbox. A sheet is rebuilt only when what it says changes (Signature); times, bars and
    // the protest map are refreshed in place through "live", so a click never lands on a component that was just replaced.
    public sealed partial class CivicPanel
    {
        private enum Page { Sheet, Back, List, Demands, Region, Trend, Grade, Records, Admin }
        private delegate void Refresher();

        private const float PaperW = 360, PaperH = 480, X = 16, W = 310, Bottom = 423;
        private Page page = Page.Sheet;
        private string shownSheet = "", shownText = "";
        private int shownTab = None, shownOrder;
        private readonly List<Refresher> live = new List<Refresher>();
        private UIPanel inner;
        private UIScrollablePanel body;
        private float y, foot, bodyTop; // Cursor inside the body, top of the button rows, top of the body.
        private SceneMap map; private int mapRevision;
        // The document on top of each pile.
        private readonly int[] docKey = new int[2];
        private readonly long[] docStamp = new long[2];
        private readonly int[] docIndex = new int[2];
        private readonly ComplaintView[] shownDoc = new ComplaintView[2];
        private int region = -1, eventRegion = -1, recordIndex, demandIndex;
        private bool incidents; private string recordText;
        private float swappedUntil;
        // An answer waits for the simulation; the stamp falls only when the answer was really taken.
        private ComplaintView pending;
        private string pendingStamp = "";
        private float pendingUntil;
        private ComplaintView decided;
        private string decidedStamp = "";
        private bool stampNow;
        private UISprite fallingStamp; private float stampStart;
        private UIPanel flash; private float flashUntil;
        private UIPanel helpWindow; private int helpIndex;

        // ---- Piles ----
        private static int TabOf(ComplaintView c) { return c.Kind == ComplaintKind.Opposition || c.Kind == ComplaintKind.Suggestion ? Opinions : Complaints; }
        private static bool Waiting(ComplaintView c) { return c.Visitor == 0 && (c.Kind == ComplaintKind.Opposition ? c.CanReject : c.CanPromise || c.CanReject); }

        // Unanswered first, then the most urgent.
        private static List<ComplaintView> Pile(int tab)
        {
            List<ComplaintView> pile = new List<ComplaintView>();
            foreach (ComplaintView c in CivicSimulation.View.Complaints) if (TabOf(c) == tab) pile.Add(c);
            pile.Sort(delegate(ComplaintView a, ComplaintView b) {
                int group = Rank(a).CompareTo(Rank(b)); if (group != 0) return group;
                int hours = a.Hours.CompareTo(b.Hours); return hours != 0 ? hours : a.Key.CompareTo(b.Key);
            });
            return pile;
        }
        private static int Rank(ComplaintView c) { return c.Visitor != 0 ? 2 : Waiting(c) ? 0 : 1; }

        private static bool Same(ComplaintView a, ComplaintView b) { return a != null && b != null && a.Key == b.Key && a.Stamp == b.Stamp; }

        private void Pick(ComplaintView c) { int tab = TabOf(c); docKey[tab] = c.Key; docStamp[tab] = c.Stamp; decided = null; }

        private void PickWaiting(int tab)
        {
            decided = null;
            if (tab > Opinions) return;
            foreach (ComplaintView c in Pile(tab)) if (Waiting(c)) { Pick(c); return; }
        }

        private ComplaintView Current(int tab, List<ComplaintView> pile)
        {
            if (decided != null && TabOf(decided) == tab) return decided;
            // An answered sheet can leave the pile before its stamp has been shown.
            if (pending != null && pending.Key == docKey[tab] && pending.Stamp == docStamp[tab] && Same(pending, shownDoc[tab])) return pending;
            // A visitor's sheet has stamp -1 until the resident arrives; the filed complaint is the same sheet.
            for (int i = 0; i < pile.Count; i++) if (pile[i].Key == docKey[tab] && (pile[i].Stamp == docStamp[tab] || docStamp[tab] == -1)) { docIndex[tab] = i; docStamp[tab] = pile[i].Stamp; return pile[i]; }
            if (pile.Count == 0) return null;
            docIndex[tab] = Math.Max(0, Math.Min(docIndex[tab], pile.Count - 1));
            // The sheet on top was closed by itself: a click meant for it must not answer the next one.
            swappedUntil = Time.realtimeSinceStartup + .6f;
            Pick(pile[docIndex[tab]]);
            return pile[docIndex[tab]];
        }

        private void Turn(int step)
        {
            List<ComplaintView> pile = Pile(open);
            if (pile.Count == 0) return;
            decided = null;
            int at = pile.FindIndex(delegate(ComplaintView c) { return c.Key == docKey[open] && c.Stamp == docStamp[open]; });
            // A sheet that has left the pile gave its place to the next one.
            at = at >= 0 ? at + step : step > 0 ? docIndex[open] : docIndex[open] - 1;
            docIndex[open] = (at % pile.Count + pile.Count) % pile.Count;
            Pick(pile[docIndex[open]]);
            page = Page.Sheet; shownOrder = step;
            Render();
        }

        private void NextSheet()
        {
            int tab = open;
            decided = null;
            foreach (ComplaintView c in Pile(tab)) if (Waiting(c) && !Same(c, shownDoc[tab])) { Pick(c); page = Page.Sheet; shownOrder = 1; Render(); return; }
            ClosePopup();
        }

        // ---- Answers ----
        private void Answer(ComplaintView c, bool accept, bool agreement, string stamp)
        {
            if (pending != null || Time.realtimeSinceStartup < swappedUntil) return;
            CivicSimulation.Decide(c.Key, c.Stamp, accept, agreement, CivicSimulation.View.Generation);
            pending = c; pendingStamp = stamp; pendingUntil = Time.realtimeSinceStartup + 3;
        }

        private void CheckAnswer()
        {
            if (pending == null) return;
            ComplaintView now = null;
            foreach (ComplaintView c in CivicSimulation.View.Complaints) if (Same(c, pending)) { now = c; break; }
            bool taken = now == null || now.CanPromise != pending.CanPromise || now.CanReject != pending.CanReject || now.CanAgree != pending.CanAgree || now.Improving != pending.Improving || now.Promised != pending.Promised;
            if (taken)
            {
                bool watching = !away && open == TabOf(pending) && Same(pending, shownDoc[open]);
                if (watching) { decided = now ?? pending; decidedStamp = pendingStamp; stampNow = true; page = Page.Sheet; }
                pending = null;
                if (watching) Render();
            }
            else if (Time.realtimeSinceStartup > pendingUntil)
            {
                pending = null;
                Flash(L.T("처리되지 않았습니다. 예산이 부족하거나 서류 상태가 바뀌었습니다."));
            }
        }

        // ---- Showing ----
        private void Render()
        {
            if (!initialized) return;
            if (open == None || away) { Swap("", "", false); return; }
            if (open == Unrest && page == Page.Demands && !CivicUnrest.View.Active) page = Page.Sheet;
            string sheet = open + "/" + page, text = L.Current + "/" + Difficulty.Level + "/";
            ComplaintView doc = null; List<ComplaintView> pile = null;
            if (open <= Opinions)
            {
                pile = Pile(open); doc = Current(open, pile);
                if (doc == null) page = Page.Sheet;
                sheet = open + "/" + page + "/" + (doc == null || page == Page.List ? "" : doc.Key + "/" + doc.Stamp);
                if (page == Page.List) { foreach (ComplaintView c in pile) text += c.Key + "|" + c.Title + "|" + c.Promised + c.Improving + c.CanReject + ";"; }
                else text += pile.Count + "/" + (doc == null ? CivicSimulation.View.HasCityHall.ToString() : docIndex[open] + Sign(doc) + ReferenceEquals(doc, decided));
#if DEV
                if (aiTest != null) aiTest.Select(doc);
#endif
            }
            else text += open == Unrest ? UnrestText() : HappyText();
            bool same = sheet == shownSheet;
            if (same && text == shownText) return;
            // Never replace a sheet under a held mouse button; the next poll does it.
            if (same && Input.GetMouseButton(0) && !stampNow) return;
            Swap(sheet, text, same);
            if (open <= Opinions) shownDoc[open] = doc;
        }

        private static string Sign(ComplaintView c)
        {
            return c.Title + "|" + c.Detail + "|" + c.Road + "|" + c.Stage + "|" + c.LocationLabel + "|" + c.CanPromise + c.CanReject + c.CanAgree + c.HasRoad + c.Improving + c.Promised;
        }

        private void Swap(string sheet, string text, bool same)
        {
            if (sheet == shownSheet && text == shownText) return;
            UIPanel old = paper;
            float scrolled = same && body != null ? body.scrollPosition.y : 0;
            int oldTab = shownTab;
            shownSheet = sheet; shownText = text;
            live.Clear(); flash = null; fallingStamp = null; body = null;
            SceneMap oldMap = map; map = null;
            paper = null; shownTab = None;
            if (sheet.Length > 0)
            {
                shownTab = open;
                paper = (UIPanel)ui.AddUIComponent(typeof(UIPanel));
                paper.name = "CivicPressurePaper";
                try { Build(); }
                catch (Exception error) { Debug.LogError("[CivicPressure] Sheet " + sheet + ": " + error); }
                if (body != null && scrolled > 0) body.scrollPosition = new Vector2(0, scrolled);
                paper.relativePosition = Resting(paper);
                // A refresh of the same sheet keeps its place behind whatever the player opened over it.
                if (same && old != null) paper.zOrder = old.zOrder;
                else { BringToFront(); if (helpWindow != null && helpWindow.isVisible) helpWindow.BringToFront(); }
            }
            int step = shownOrder; shownOrder = 0;
            if (old == null) { if (paper != null) Slide(paper, Hidden(paper), Resting(paper), .21f, 0, true, false); }
            else if (paper == null) Slide(old, old.relativePosition, Hidden(old), .17f, 0, false, true);
            else if (same) { UnityEngine.Object.Destroy(old.gameObject); old.isVisible = false; }
            else if (oldTab != shownTab)
            {
                Slide(old, old.relativePosition, Hidden(old), .15f, 0, false, true);
                Slide(paper, Hidden(paper), Resting(paper), .21f, UnrestSettings.Animations ? .14f : 0, true, false);
            }
            else if (step < 0)
            {
                // Going back: the earlier sheet comes out over the current one.
                Slide(paper, Hidden(paper), Resting(paper), .21f, 0, true, false);
                if (UnrestSettings.Animations) tweens.Add(new Tween { Target = old, From = old.relativePosition, To = old.relativePosition, Start = Time.realtimeSinceStartup, Duration = .21f, Remove = true });
                else UnityEngine.Object.Destroy(old.gameObject);
            }
            else
            {
                Vector2 rest = Resting(paper);
                Slide(paper, rest + new Vector2(0, 14 * Paper.Scale), rest, .21f, 0, true, false);
                old.BringToFront(); BringToFront();
                Slide(old, old.relativePosition, Hidden(old), .21f, 0, false, true);
            }
            if (old != null) { old.isInteractive = false; foreach (UIComponent c in old.GetComponentsInChildren<UIComponent>()) c.isInteractive = false; }
            // The old map picture is still on the leaving sheet for a moment.
            if (oldMap != null) oldMap.Retire(.4f);
        }

        // Size or language changed.
        private void Rebuild()
        {
            if (paper != null) { UnityEngine.Object.Destroy(paper.gameObject); paper.isVisible = false; paper = null; }
            if (map != null) { map.Release(); map = null; }
            foreach (Tween t in tweens) if (t.Remove && t.Target != null) UnityEngine.Object.Destroy(t.Target.gameObject);
            tweens.Clear(); shownSheet = shownText = ""; body = null;
            if (away) StepAside(); else { Render(); if (paper != null) { tweens.Clear(); paper.relativePosition = Resting(paper); } }
            PlaceTabs();
        }

        private void Frame()
        {
            CheckAnswer();
            if (paper == null) return;
            foreach (Refresher r in live) r();
            if (flash != null && Time.realtimeSinceStartup > flashUntil) { UnityEngine.Object.Destroy(flash.gameObject); flash = null; }
            if (fallingStamp != null)
            {
                float f = Mathf.Clamp01((Time.realtimeSinceStartup - stampStart) / .15f), size = 62 * (2 - f * f);
                PlaceStamp(fallingStamp, size); fallingStamp.opacity = f;
                if (f >= 1) fallingStamp = null;
            }
        }

        private void Flash(string text)
        {
            if (paper == null || inner == null) return;
            if (flash != null) UnityEngine.Object.Destroy(flash.gameObject);
            flash = inner.AddUIComponent<UIPanel>();
            float h = Paper.Measure(text, W - 16, 13, 0).y + 12;
            Paper.Place(flash, X, 14, W, h);
            Paper.Fill(flash, 0, 0, W, h, Paper.Ink);
            Paper.Text(flash, text, 8, 6, W - 16, 13, Paper.White, 0);
            flashUntil = Time.realtimeSinceStartup + 4;
        }

        // ---- Building blocks ----
        private static string Head(string text) { int cut = text.IndexOf(" · ", StringComparison.Ordinal); return cut < 0 ? text : text.Substring(0, cut); }
        private static string Rest(string text) { int cut = text.IndexOf(" · ", StringComparison.Ordinal); return cut < 0 ? "" : text.Substring(cut + 3); }

        // "3시간 20분"; the caption beside it already says that it is game time.
        private static string Hours(double hours)
        {
            if (hours <= 0) return L.T("다음 집계에서 확인");
            int minutes = (int)Math.Ceiling(hours * 60);
            string unit = L.T("분 · 게임 시간"); int cut = unit.IndexOfAny(new char[] { '·', '・' });
            if (cut > 0) unit = unit.Substring(0, cut).TrimEnd();
            return ((minutes >= 60 ? minutes / 60 + L.T("시간 ") : "") + (minutes % 60 > 0 || minutes < 60 ? minutes % 60 + unit : "")).Trim();
        }

        private void Sheet(float height, string tag, bool turn, bool goBack)
        {
            float end;
            inner = Paper.Board(paper, PaperW, height, TabColors[open], tag, out end);
            foot = height - 57; y = 0;
            float x = PaperW - 5 - 30;
            Paper.Link(paper, "»", x, 3, 28, 30, 18, Paper.TopInk, delegate { ClosePopup(); }).tooltip = L.T("접기");
            if (goBack)
            {
                string caption = L.T("돌아가기"); float w = Paper.Measure(caption, 0, 14, Paper.OneLine).x + 14;
                Paper.Link(paper, caption, x - w - 2, 3, w, 30, 14, Paper.TopInk, delegate { page = Page.Sheet; Render(); });
            }
            else if (turn && page != Page.List)
            {
                // These stay in place on a stamped or a last sheet as well; arrows with nowhere to go only turn grey.
                bool answered = decided != null && TabOf(decided) == open;
                List<ComplaintView> pile = Pile(open);
                int count = pile.Count, at = docIndex[open];
                bool more = pile.Exists(delegate(ComplaintView c) { return c.Key != docKey[open] || c.Stamp != docStamp[open]; });
                string list = L.T("목록"); float w = Mathf.Min(70, Paper.Measure(list, 0, 14, Paper.OneLine).x + 12);
                Paper.Link(paper, list, x -= w, 3, w, 30, 14, Paper.TopInk, delegate { decided = null; page = Page.List; Render(); });
                UIButton next = Paper.Link(paper, "›", x -= 28, 3, 28, 30, 20, Paper.TopInk, delegate { Turn(1); }), back = Paper.Link(paper, "‹", x -= 28, 3, 28, 30, 20, Paper.TopInk, delegate { Turn(-1); });
                next.tooltip = L.T("다음"); back.tooltip = L.T("이전");
                next.disabledTextColor = back.disabledTextColor = Paper.Ink2; next.isEnabled = back.isEnabled = more;
                if (!answered && x - end > 34) Paper.Text(paper, at + 1 + " / " + count, end + 6, 10, x - end - 8, 13, Paper.TopInk, Paper.OneLine);
            }
        }

        // Small line, title and the approval box with its stamp. Returns nothing; the body starts below it.
        private void Header(string small, string title, bool box, string stamp)
        {
            float top = 13, w = box ? W - 116 : W;
            if (small.Length > 0) { Paper.Text(inner, small, X, top, w, 13, Paper.Ink2, Paper.OneLine); top += 17; }
            else if (box) top += 12;
            UILabel t = Paper.Text(inner, title, X, top, w, 21, Paper.Ink, Paper.Bold | Paper.OneLine);
            float end = top + Paper.Height(t) + 5;
            if (box)
            {
                float left = X + W - 107;
                Paper.Frame(inner, left, 13, 107, 54, Paper.Ink); Paper.Fill(inner, left, 31, 107, 1, Paper.Ink); Paper.Fill(inner, left + 53, 13, 1, 54, Paper.Ink);
                Paper.Text(inner, L.T("구청"), left + 2, 14, 50, 13, Paper.Ink, Paper.Center | Paper.OneLine);
                Paper.Text(inner, L.T("시장"), left + 55, 14, 50, 13, Paper.Ink, Paper.Center | Paper.OneLine);
                Paper.Text(inner, L.T("접수"), left + 2, 40, 50, 13, Paper.Blue, Paper.Center | Paper.OneLine);
                end = Mathf.Max(end, 75);
            }
            Paper.Fill(inner, X, end, W, 2, Paper.Ink);
            bodyTop = end + 2;
            if (stamp.Length > 0)
            {
                UISprite s = Paper.Picture(inner, "stamp." + stamp + "." + (L.Current < L.BuiltIn ? L.Current : L.English), 0, 0, 62, 62);
                PlaceStamp(s, 62);
                if (stampNow && UnrestSettings.Animations) { fallingStamp = s; stampStart = Time.realtimeSinceStartup; s.opacity = 0; }
            }
            stampNow = false;
        }

        private static void PlaceStamp(UISprite s, float size)
        {
            Paper.Place(s, X + W - 23 - size / 2, 45 - size / 2, size, size);
        }

        // One row of equal buttons above the previous one. Captions and actions come in pairs.
        private UIButton[] Row(float height, string[] captions, string[] looks, MouseEventHandler[] clicks)
        {
            foot -= height;
            float w = (W - 6 * (captions.Length - 1)) / captions.Length;
            UIButton[] made = new UIButton[captions.Length];
            for (int i = 0; i < captions.Length; i++) made[i] = Paper.Button(inner, captions[i], X + i * (w + 6), foot, w, height, looks[i], clicks[i]);
            foot -= 6;
            return made;
        }

        private void OpenBody() { body = Paper.Scroll(inner, X, bodyTop, W + 2, foot - bodyTop - 2); y = 7; }
        private void CloseBody() { Paper.Bar(body, X + W + 6, bodyTop + 4, foot - bodyTop - 8, y); }

        private UILabel Line(string text, float px, Color32 color, int style)
        {
            UILabel label = Paper.Text(body, text, 0, y, W, px, color, style);
            y += Paper.Height(label) + 3;
            return label;
        }

        private void Rule() { Paper.Fill(body, 0, y, W, 1, Paper.Rule); y += 1; }

        // Two-column rows with a shared caption width.
        private UILabel[] Table(List<string[]> rows)
        {
            float w = 30;
            foreach (string[] r in rows) w = Mathf.Max(w, Paper.Measure(r[0], 0, 13, Paper.OneLine).x + 2);
            w = Mathf.Min(w, 126);
            UILabel[] values = new UILabel[rows.Count];
            Rule();
            for (int i = 0; i < rows.Count; i++)
            {
                UILabel caption = Paper.Text(body, rows[i][0], 0, y + 5, w, 13, Paper.Ink2, 0);
                values[i] = Paper.Text(body, rows[i][1], w + 10, y + 4, W - w - 10, 14, Paper.Ink, 0);
                y += Mathf.Max(Paper.Height(caption), Paper.Height(values[i])) + 9;
                Rule();
            }
            return values;
        }

        private static string[] Pair(string a, string b) { return new string[] { a, b }; }

        // Turns the simulation's plain text into paper: "caption: value" lines become table rows, the rest paragraphs.
        private void Prose(string text)
        {
            List<string[]> rows = new List<string[]>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int cut = line.IndexOf(": ", StringComparison.Ordinal);
                if (cut < 0) cut = line.IndexOf('：');
                if (line.Length > 0 && cut > 0 && cut <= 24 && cut + 1 < line.Length) { rows.Add(Pair(line.Substring(0, cut), line.Substring(cut + 1).Trim())); continue; }
                if (rows.Count > 0) { Table(rows); rows.Clear(); y += 4; }
                if (line.Length > 0) Line(line, 14, Paper.Ink, 0); else y += 3;
            }
            if (rows.Count > 0) Table(rows);
        }

        private delegate string TextSource();
        private void Live(UILabel label, float px, int style, TextSource source)
        {
            string last = label.text;
            live.Add(delegate {
                string now = source();
                if (now == last) return;
                last = now; float h = label.height; Paper.Write(label, now, px, style); label.height = h;
            });
        }

        private void Build()
        {
            if (open <= Opinions)
            {
                List<ComplaintView> pile = Pile(open);
                ComplaintView doc = Current(open, pile);
                if (page == Page.List) BuildList(pile);
                else if (doc == null) BuildEmpty();
                else if (page == Page.Back) BuildBack(doc);
                else BuildDocument(doc, pile);
            }
            else if (open == Unrest)
            {
                UnrestView u = CivicUnrest.View;
                if (page == Page.Demands && u.Active) BuildDemands();
                else if (u.Active) BuildUnrest(u);
                else if (u.Announced) BuildNotice(u);
                else BuildCalm(u);
            }
            else switch (page)
            {
                case Page.Region: BuildRegion(); break;
                case Page.Trend: BuildTrend(); break;
                case Page.Grade: BuildGrade(); break;
                case Page.Records: BuildRecords(); break;
                case Page.Admin: BuildAdmin(); break;
                default: BuildCity(); break;
            }
        }

        // ---- Complaints and opinions ----
        private void BuildEmpty()
        {
            CityView view = CivicSimulation.View;
            Sheet(view.HasCityHall ? 300 : 360, L.T(TabNames[open]), false, false);
            Header("", L.T("비어 있음"), false, "");
            if (!view.HasCityHall) Row(35, new string[] { L.T("행정청 지정") }, new string[] { "go" }, new MouseEventHandler[] { delegate { Open(Happy, Page.Admin); } });
            OpenBody();
            if (view.HasCityHall) Line(L.T(open == Complaints ? "현재 접수된 민원이 없습니다." : "지금 들어온 반대나 건의가 없습니다."), 14, Paper.Ink, 0);
            else Line(L.T("먼저 시청으로 쓸 건물을 정해 주세요. 지정하면 시민을 집계하고 민원을 받기 시작합니다."), 14, Paper.Ink, 0);
            CloseBody();
        }

        private void BuildList(List<ComplaintView> pile)
        {
            Sheet(PaperH, L.T(TabNames[open]), true, true);
            Header("", L.T("기한이 급한 순서"), false, "");
            OpenBody(); y = 0;
            int shown = Math.Min(pile.Count, 60); // shortcut: 60 rows, turn into recycled rows if cities ever pile up more.
            for (int i = 0; i < shown; i++)
            {
                ComplaintView c = pile[i];
                Paper.RowHit(body, 0, y, W, 58, delegate { Pick(c); page = Page.Sheet; Render(); }).tooltip = c.Title;
                Paper.Art(body, c.Art, 0, y + 6, 62);
                UILabel title = Paper.Text(body, c.Title, 72, y + 5, W - 74, 14, Paper.Ink, Paper.Bold);
                if (Paper.Height(title) > 38) { title.wordWrap = false; Paper.Write(title, c.Title, 14, Paper.Bold | Paper.OneLine); title.isInteractive = false; }
                string state = c.Visitor != 0 ? L.T("방문 접수 중") : c.Promised || c.Improving ? L.T("답변함") : "";
                UILabel time = Paper.Text(body, Hours(c.Hours) + (state.Length > 0 ? ", " + state : ""), 72, y + 39, W - 74, 13, c.Hours < 24 && Waiting(c) ? Paper.Red : Paper.Ink2, Paper.OneLine);
                Live(time, 13, Paper.OneLine, delegate { ComplaintView n = Latest(c); return Hours(n.Hours) + (state.Length > 0 ? ", " + state : ""); });
                y += 58; Paper.Fill(body, 0, y, W, 1, Paper.Rule); y += 1;
            }
            if (pile.Count > shown) Line(string.Format(L.T("급한 {0}건만 표시합니다."), shown), 13, Paper.Ink2, 0);
            CloseBody();
        }

        private static ComplaintView Latest(ComplaintView c)
        {
            foreach (ComplaintView n in CivicSimulation.View.Complaints) if (Same(n, c)) return n;
            return c;
        }

        private static string DueCaption(ComplaintView c)
        {
            string text = c.Visitor != 0 ? L.T("방문 접수 대기 최대  ") :
                c.Kind == ComplaintKind.Opposition ? c.Improving ? L.T("합의 이행 기한까지  ") : c.CanReject ? L.T("주민 반대 응답 기한까지  ") : L.T("집회 예고까지  ") :
                c.Kind == ComplaintKind.Suggestion ? c.Improving ? L.T("건의 이행 기한까지  ") : L.T("건의 답변 기한까지  ") :
                c.Improving ? L.T("개선 확인 완료까지  ") : c.Odd ? L.T("답변 기한까지  ") : L.T("대응 기한까지  ");
            return text.Trim();
        }

        // Picture on the left, deadline on the right. Returns the cursor below the deadline.
        private float Deadline(ComplaintView c)
        {
            const float left = 160, w = 150;
            Paper.Art(body, c.Art, 0, y, 148);
            UILabel caption = Paper.Text(body, DueCaption(c), left, y - 1, w, 13, Paper.Ink2, 0);
            float at = y + Paper.Height(caption) - 1;
            bool late = c.Hours <= 0 && c.Visitor == 0 && !c.Improving;
            UILabel big = Paper.Text(body, late ? L.T("대응 기한이 지났습니다") : Hours(c.Hours), left, at, w, late ? 14 : 20, Paper.Ink, Paper.Bold | Paper.OneLine);
            float ruler = at + 27;
            UISprite bar = Paper.Fill(body, left, ruler, w, 5, Paper.Ink);
            for (int i = 0; i <= 8; i++) Paper.Fill(body, left + (w - 1) * i / 8, ruler, 1, 8, Paper.Ink);
            UISprite line = Paper.Fill(body, left, ruler + 8, w, 1, Paper.Ink);
            float full = w * Paper.Scale;
            Refresher refresh = delegate {
                double hours = Latest(c).Hours;
                Color32 color = hours < 24 && !c.Improving && c.Visitor == 0 ? Paper.Red : Paper.Ink;
                Paper.Tint(big, color); bar.color = color; line.color = color;
                bar.isVisible = hours > 0;
                bar.width = Mathf.Max(1, Mathf.Round(full * Mathf.Clamp01((float)(hours / 72))));
            };
            refresh(); live.Add(refresh);
            if (!late) Live(big, 20, Paper.Bold | Paper.OneLine, delegate { return Hours(Latest(c).Hours); });
            return ruler + 14;
        }

        // Share of affected residents against the filing and closing thresholds.
        private float Meter(ComplaintView c, float at)
        {
            if (c.Rate < 0 || c.OpenRate <= 0) return at;
            const float left = 160, w = 150;
            double full = Math.Max(c.OpenRate * 3, c.Rate);
            Paper.Frame(body, left, at + 4, w, 9, Paper.Ink);
            Paper.Fill(body, left + 1, at + 5, Mathf.Max(1, (float)(c.Rate / full) * (w - 2)), 7, Paper.Red);
            float close = left + (float)(c.CloseRate / full) * w, start = left + (float)(c.OpenRate / full) * w;
            Paper.Fill(body, close, at + 1, 2, 15, Paper.Ink); Paper.Fill(body, start, at + 1, 2, 15, Paper.Ink);
            string from = (c.CloseRate * 100).ToString("0.##"), to = (c.OpenRate * 100).ToString("0.##") + "%";
            float first = Paper.Measure(from, 0, 12, Paper.OneLine).x;
            float a = Mathf.Max(left, close - first / 2), b = Mathf.Max(a + first + 5, start - 6);
            Paper.Text(body, from, a, at + 16, first + 2, 12, Paper.Ink2, Paper.OneLine);
            Paper.Text(body, to, b, at + 16, left + w - b, 12, Paper.Ink2, Paper.OneLine);
            UIButton tip = Paper.Hit(body, left, at, w, 32, null);
            tip.tooltip = (c.Rate * 100).ToString("0.###") + L.T("% · 접수 > ") + (c.OpenRate * 100).ToString("0.###") + L.T("% · 종결 ≤ ") + (c.CloseRate * 100).ToString("0.###") + L.T("% (3시간 유지)");
            return at + 34;
        }

        private float Side(string caption, string text, float at)
        {
            if (caption.Length > 0) at += Paper.Height(Paper.Text(body, caption, 160, at, 150, 13, Paper.Ink2, Paper.OneLine)) - 1;
            return at + Paper.Height(Paper.Text(body, text, 160, at, 150, 13, Paper.Ink, 0)) + 2;
        }

        private void BuildDocument(ComplaintView c, List<ComplaintView> pile)
        {
            bool answered = ReferenceEquals(c, decided), opposition = c.Kind == ComplaintKind.Opposition, suggestion = c.Kind == ComplaintKind.Suggestion;
            string stamp = answered ? decidedStamp : opposition ? c.Improving ? "agree" : !c.CanReject ? "force" : "" : c.Promised ? "yes" : "";
            Sheet(PaperH, L.T(TabNames[open]), true, false);
            Header(Head(c.Stage), L.T(opposition ? "주민 반대 의견서" : suggestion ? "주민 건의서" : "민원 접수서"), true, stamp);

            string next = L.T("접기");
            foreach (ComplaintView other in pile) if (Waiting(other) && !Same(other, c)) { next = L.T("다음 서류"); break; }
            string place = string.IsNullOrEmpty(c.LocationLabel) ? L.T("문제 장소 보기") : c.LocationLabel;
            MouseEventHandler go = delegate { ShowPlace(Latest(c)); }, turn = delegate { NextSheet(); };
            if (answered) Row(35, new string[] { next }, new string[] { "go" }, new MouseEventHandler[] { turn });
            else if (opposition) Choices(c);
            else if (c.Visitor != 0) Row(35, new string[] { place }, new string[] { "go" }, new MouseEventHandler[] { go });
            else
            {
                if (!c.CanPromise && !c.CanReject) Row(35, new string[] { next }, new string[] { "b" }, new MouseEventHandler[] { turn });
                else
                {
                    UIButton[] row = Row(35, new string[] { L.T(c.Odd ? "수락 · 검토 접수" : suggestion ? "수락 · 추진 약속" : "수락 · 개선 약속"), L.T(suggestion ? "보류" : "거절") }, new string[] { "go", "b" },
                        new MouseEventHandler[] { delegate { Answer(c, true, false, "yes"); }, delegate { Answer(c, false, false, suggestion ? "hold" : "no"); } });
                    row[0].isEnabled = c.CanPromise; row[1].isEnabled = c.CanReject;
                    if (suggestion) { row[0].tooltip = L.T("기한 안에 서비스를 개선하면 구청 신뢰가 오릅니다."); row[1].tooltip = L.T("불이익 없이 건의를 닫습니다."); }
                    else row[1].tooltip = c.Odd ? L.T("불이익 없이 기타 요구를 종결합니다.") : L.T("민원을 종결해도 생활 문제의 행복도 감점은 남습니다.") + " " + L.T("문제가 지속되면 유예기간 이후 다시 접수될 수 있습니다.");
                }
                if (suggestion) Row(35, new string[] { place }, new string[] { "b" }, new MouseEventHandler[] { go })[0].isEnabled = c.HasRoad;
                else if (!c.Odd)
                {
                    UIButton[] row = Row(35, new string[] { place, L.T(Difficulty.Level >= 5 ? "자세히" : Difficulty.Level == 4 ? "판정 기준" : "원인과 해결") }, new string[] { "b", "b" },
                        new MouseEventHandler[] { go, delegate { page = Page.Back; Render(); } });
                    row[0].isEnabled = c.HasRoad;
                }
            }

            OpenBody();
            Line(c.Title, 16, Paper.Ink, Paper.Bold); y += 4;
            float top = y, at = Deadline(c);
            string[] detail = c.Detail.Split('\n');
            if (c.Kind == ComplaintKind.Complaint && c.Visitor == 0 && !c.Odd) at = Meter(c, Side(L.T("피해"), detail[0].Replace(" · ", "\n"), at));
            else if (opposition) at = Side("", detail[0].Replace(" · ", "\n"), at);
            y = Mathf.Max(at, top + 112) + 6;
            if (opposition)
            {
                for (int i = 1; i < detail.Length; i++) Line(detail[i].Replace(" · ", "\n"), 13, Paper.Ink2, 0);
                UILabel sign = Paper.Text(body, L.T("서명란:"), 0, y + 5, 70, 13, Paper.Ink2, Paper.OneLine);
                Paper.Picture(body, "sign", 74, y, 236, 25); y += 26; Rule(); y += 4;
                if (!answered) Line(c.Road, 13, Paper.Ink, 0);
                UIButton link = Paper.Link(body, place, 0, y, Mathf.Min(W, Paper.Measure(place, 0, 13, Paper.OneLine).x + 14), 24, 13, Paper.Blue, go);
                link.isEnabled = c.HasRoad; y += 26;
            }
            else if (suggestion) { Line(c.Detail, 14, Paper.Ink, 0); Line(c.Road.Replace(" · ", "\n"), 13, Paper.Ink2, 0); }
            else if (c.Visitor != 0) { Line(c.Detail, 14, Paper.Ink, 0); y += 3; Line(c.Road, 13, Paper.Ink2, 0); }
            else
            {
                if (c.JobAdvice.Length > 0) Jobs(c);
                List<string[]> rows = new List<string[]>();
                string state = Rest(c.Stage);
                if (c.Odd && c.Promised) state = L.T("검토 접수");
                if (state.Length > 0) rows.Add(Pair(L.T("처리"), state));
                if (c.Schools.Length > 0) rows.Add(Pair(L.T("미배정 학생"), c.Schools.Replace(" · ", "\n")));
                rows.Add(Pair(L.T("민원인"), c.Odd ? c.Road : c.Voice));
                Table(rows);
                if (c.Odd && !c.Promised) { y += 5; Line(L.T("거절해도 불이익이 없습니다."), 13, Paper.Ink2, 0); }
            }
            CloseBody();
        }

        // Facility opposition: three answers written as ballot lines.
        private void Choices(ComplaintView c)
        {
            List<string[]> rows = new List<string[]>();
            rows.Add(new string[] { L.T("설명회·보상"), c.Price, L.T("표시된 비용을 지출해 주민 반대를 해소합니다. 예고된 집회도 취소됩니다.") });
            if (c.CanAgree) rows.Add(new string[] { L.T("조건부 합의"), c.Terms, L.T("비용 없이 주민이 요구한 조건(공원·나무·병원)을 72시간 안에 지키기로 합니다. 지키면 구청 신뢰가 오르고, 못 지키면 강행과 같은 결과가 됩니다.") });
            if (c.CanReject) rows.Add(new string[] { L.T("강행"), c.Outcome.Replace(" · ", ", "), L.T("보상 없이 시설 운영을 계속합니다. 난이도에 따라 신뢰 하락과 행복도 감점, 집회 또는 폭동 예고가 따릅니다.") });
            foot += 6;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                int kind = i == 0 ? 0 : i == 1 && c.CanAgree ? 1 : 2;
                foot -= 32;
                UIButton hit = Paper.RowHit(inner, X, foot, W, 32, delegate { Answer(c, kind == 0, kind == 1, kind == 0 ? "paid" : kind == 1 ? "agree" : "force"); });
                hit.tooltip = rows[i][2];
                Paper.Fill(inner, X + 2, foot + 8, 16, 16, Paper.White); Paper.Frame(inner, X + 2, foot + 8, 16, 16, Paper.Ink);
                UISprite mark = Paper.Picture(inner, "mark", X + 2, foot + 8, 16, 16); mark.isVisible = false;
                hit.eventMouseEnter += delegate { mark.isVisible = true; }; hit.eventMouseLeave += delegate { mark.isVisible = false; };
                float name = Mathf.Min(130, Paper.Measure(rows[i][0], 0, 14, Paper.Bold | Paper.OneLine).x + 2);
                Paper.Text(inner, rows[i][0], X + 27, foot + 6, name, 14, Paper.Ink, Paper.Bold | Paper.OneLine);
                float px = 13; float room = W - name - 34;
                while (px > 10 && Paper.Measure(rows[i][1], room, px, 0).y > 31) px -= .5f;
                UILabel note = Paper.Text(inner, rows[i][1], X + 32 + name, foot, room, px, kind == 2 ? Paper.Red : Paper.Ink2, Paper.Right);
                note.relativePosition = new Vector3(note.relativePosition.x, Mathf.Round((foot + 16 - Paper.Height(note) / 2) * Paper.Scale));
                Paper.Fill(inner, X, foot, W, 1, i == 0 ? Paper.Ink : Paper.Rule);
            }
            foot -= 6;
        }

        // Back of a complaint: criteria and remedies (as far as the difficulty allows), then every measured detail.
        private void BuildBack(ComplaintView c)
        {
            Sheet(PaperH, L.T(TabNames[open]), true, false);
            Header("", c.Title, false, "");
            Row(35, new string[] { L.T("앞면으로"), string.IsNullOrEmpty(c.LocationLabel) ? L.T("문제 장소 보기") : c.LocationLabel }, new string[] { "b", "b" },
                new MouseEventHandler[] { delegate { page = Page.Sheet; Render(); }, delegate { ShowPlace(Latest(c)); } })[1].isEnabled = c.HasRoad;
            OpenBody();
            string[] sections = ComplaintGuide.Sections(c), heads = { L.T("판정 기준"), L.T("확인할 해결 방법") };
            for (int i = 0; i < sections.Length && i < ComplaintGuide.Help; i++) { Line(heads[i], 14, Paper.Ink, Paper.Bold); Line(sections[i], 14, Paper.Ink, 0); y += 5; }
            Line(L.T("상세 집계"), 14, Paper.Ink, Paper.Bold);
            Line(c.Detail, 13, Paper.Ink, 0); y += 4;
            // The first paragraph is the resident's sentence, already on the front.
            int skip = c.Road.IndexOf("\n\n", StringComparison.Ordinal);
            Line(skip < 0 ? c.Road : c.Road.Substring(skip + 2), 13, Paper.Ink2, 0);
            CloseBody();
        }

        // ---- Protests and riots ----
        private string UnrestText()
        {
            UnrestView u = CivicUnrest.View;
            if (!u.Active) return u.Announced ? "notice" + u.AnnouncedOrigin + "/" + u.AnnouncedReason + u.AnnouncedRoad : "calm" + u.Text + "/" + eventRegion + RegionName(eventRegion) + CivicSimulation.View.HasCityHall + CanStage();
            string text = (u.Riot ? "riot" : "march") + u.Police + (u.PoliceVehicle != 0) + u.LocalStage + u.MeetingPending + u.Origin + u.DispatchStatus + followingPolice;
            if (page == Page.Demands) { string[] pages = CivicSimulation.Demands(); demandIndex = (demandIndex % pages.Length + pages.Length) % pages.Length; text += demandIndex + pages[demandIndex]; }
            else { if (map != null && map.Stale(u)) mapRevision++; text += mapRevision; }
            return text;
        }

        private void MapHere()
        {
            map = new SceneMap(inner, X, bodyTop + 8);
            live.Add(delegate { if (map != null) map.Tick(); });
            bodyTop += 8 + SceneMap.H + 4;
        }

        private void BuildNotice(UnrestView u)
        {
            Sheet(PaperH - 30, L.T(TabNames[Unrest]), false, false);
            CityView city = CivicSimulation.View;
            Header(RegionName(u.AnnouncedOrigin), L.T("집회 사전 예고"), false, "");
            MapHere(); map.PaintNotice(city, u.AnnouncedOrigin, u.AnnouncedSince);
            ComplaintView cause = null;
            foreach (ComplaintView c in city.Complaints)
                if (c.Kind == ComplaintKind.Complaint && !c.Odd && c.Visitor == 0 && c.Art == u.AnnouncedReason.ToString() && (u.AnnouncedOrigin < 0 || c.Region == u.AnnouncedOrigin)) { cause = c; break; }
            Row(35, new string[] { L.T("원인이 된 민원 열기") }, new string[] { "go" }, new MouseEventHandler[] { delegate { if (cause != null) { Pick(cause); Open(Complaints, Page.Sheet); } } })[0].isEnabled = cause != null;
            OpenBody();
            List<string[]> rows = new List<string[]>();
            rows.Add(Pair(L.T("원인"), Happiness.Reasons[u.AnnouncedReason]));
            rows.Add(Pair(L.T("시작까지"), Hours(u.AnnouncedHours)));
            rows.Add(Pair(L.T("안내"), L.T("원인 개선·행복도 회복 시 예고 취소")));
            UILabel[] values = Table(rows);
            Paper.Tint(values[1], Paper.Red);
            Live(values[1], 14, 0, delegate { return Hours(CivicUnrest.View.AnnouncedHours); });
            y += 4; Line(L.T("예고 중에는 군중 생성과 도로 통제가 없습니다."), 13, Paper.Ink2, 0);
            Line(u.AnnouncedRoad, 13, Paper.Ink2, 0);
            CloseBody();
        }

        private void BuildUnrest(UnrestView u)
        {
            Sheet(PaperH, L.T(TabNames[Unrest]), false, false);
            if (u.Riot)
            {
                Paper.Fill(inner, 0, 0, PaperW - 18, 60, Paper.Red);
                Paper.Text(inner, u.Origin, X, 9, W, 13, Paper.White, Paper.OneLine);
                Paper.Text(inner, u.Stage, X, 25, W, 22, Paper.White, Paper.Bold | Paper.OneLine);
                bodyTop = 60;
            }
            else Header(u.Origin, L.T("시위 진행 중"), false, "");
            if (u.Scene != null) { MapHere(); map.PaintEvent(u); live.Add(delegate { UnrestView n = CivicUnrest.View; if (map != null && n.Active && n.Scene != null) map.Move(n, false); }); }

            MouseEventHandler place = delegate { UnrestView n = CivicUnrest.View; if (n.Active) GoTo(n.Position, 120); }, demands = delegate { demandIndex = 0; page = Page.Demands; Render(); };
            if (u.MeetingPending)
                Row(35, new string[] { L.T("면담 수락"), L.T("면담 거절") }, new string[] { "go", "b" }, new MouseEventHandler[] {
                    delegate { CivicUnrest.RequestMeeting(CivicUnrest.View.MeetingStamp, true); }, delegate { CivicUnrest.RequestMeeting(CivicUnrest.View.MeetingStamp, false); } });
            if (!u.Riot)
            {
                UIButton turn = Row(30, new string[] { L.T("폭동으로 전환") }, new string[] { "b" }, new MouseEventHandler[] { delegate { CivicUnrest.RequestEvent(CivicSimulation.View.Generation, eventRegion, true); } })[0];
                turn.tooltip = L.T("시위를 폭동으로 전환하거나 새 폭동 발생 · 실제 건물/도로 피해 · 경찰 도착 후 진압 필요");
            }
            Row(35, new string[] { L.T("현장 보기"), L.T("요구사항 보기") }, new string[] { "b", "b" }, new MouseEventHandler[] { place, demands });
            if (u.Riot)
            {
                bool called = u.PoliceVehicle != 0;
                UIButton police = Row(46, new string[] { L.T(!called ? "경찰 출동 요청" : followingPolice ? "경찰차 추적 중지" : "경찰차 보기") }, new string[] { "pol" }, new MouseEventHandler[] { delegate { Police(); } })[0];
                police.isEnabled = called || !u.Police;
                if (called) police.tooltip = L.T("출동 차량 중 대표 차량을 따라봅니다. 다시 누르면 추적을 멈춥니다.");
            }

            OpenBody();
            if (u.MeetingPending) Line(u.DispatchStatus, 14, Paper.Ink, Paper.Bold);
            List<string[]> rows = new List<string[]>();
            if (u.Riot)
            {
                rows.Add(Pair(L.T("피해"), Harm(map)));
                rows.Add(Pair(L.T("경찰"), PoliceText(u)));
                rows.Add(Pair(L.T("현장"), L.T(u.Police ? "현장 진압 중 · 남은 저항 인원과 경찰 상태로 승패 결정" : "경찰 도착 대기 · 현장 전투로 진압 판정")));
                UILabel[] values = Table(rows);
                if (u.PoliceVehicle == 0) Paper.Tint(values[1], Paper.Red);
                if (map != null) Live(values[0], 14, 0, delegate { return Harm(map); });
                Live(values[1], 14, 0, delegate { return PoliceText(CivicUnrest.View); });
            }
            else
            {
                string cause = u.Scene == null ? "" : u.Scene.Cause;
                float top = y;
                rows.Add(Pair(L.T("원인"), cause.Length > 0 ? cause : L.T(u.FacilityOpposition ? "시설 반대 집회" : u.Manual ? "수동 발생" : "자연 발생")));
                rows.Add(Pair(L.T("현재 상태"), u.Stage));
                rows.Add(Pair(L.T("해산까지"), LeaveText(u)));
                UILabel[] values = Table(rows);
                Live(values[1], 14, 0, delegate { return CivicUnrest.View.Stage; });
                Live(values[2], 14, 0, delegate { return LeaveText(CivicUnrest.View); });
                Paper.Hit(body, 0, top, W, y - top, null).tooltip = u.Manual ? L.T("수동 사건은 48 게임 시간 경과가 필요합니다.") : L.T("48 게임 시간 경과 또는 발생 지역의 모든 문제 해결 중 하나를 충족해야 합니다.");
            }
            if (!u.MeetingPending && u.DispatchStatus.Length > 0) { y += 4; Line(u.DispatchStatus, 13, Paper.Ink2, 0); }
            CloseBody();
        }

        private void Police()
        {
            UnrestView u = CivicUnrest.View;
            if (u.PoliceVehicle == 0) { CivicUnrest.RequestPolice(); return; }
            CameraController camera = ToolsModifierControl.cameraController;
            if (camera == null) return;
            if (followingPolice) { followingPolice = false; Render(); return; }
            GoTo(u.PolicePosition, 60);
            followingPolice = true;
        }

        private static string Harm(SceneMap map)
        {
            if (map == null) return "";
            string text = "";
            if (map.Burning > 0) text += L.T("불타는 건물") + " " + map.Burning;
            if (map.Fallen > 0) text += (text.Length > 0 ? ", " : "") + L.T("무너진 건물") + " " + map.Fallen;
            if (map.Broken > 0) text += (text.Length > 0 ? ", " : "") + L.T("부서진 도로") + " " + map.Broken;
            return text.Length > 0 ? text : L.T("아직 없음");
        }

        private static string PoliceText(UnrestView u)
        {
            if (u.PoliceVehicle == 0) return L.T("아직 현장으로 가는 경찰차가 없습니다.");
            int armed = 0;
            if (u.Scene != null) foreach (bool a in u.Scene.Armed) if (a) armed++;
            string text = u.PoliceCount + L.T("대 출동") + " · " + (u.Police ? L.T("[도착] 경찰차 현장 대치 중") : L.T("이동 중"));
            return armed > 0 ? text + "\n" + string.Format(L.T("무장 지원 {0}대"), armed) : text;
        }

        private static string LeaveText(UnrestView u)
        {
            if (u.Elapsed) return L.T("48시간 경과");
            if (u.Resolved) return L.T("지역 문제 해결");
            if (u.LocalStage) return L.T("구청 대응 중 · 시청 이관 대기");
            return u.RemainingHours.ToString("0.0") + L.T(" 게임 시간 남음");
        }

        private void BuildDemands()
        {
            string[] pages = CivicSimulation.Demands();
            demandIndex = (demandIndex % pages.Length + pages.Length) % pages.Length;
            Sheet(PaperH, L.T(TabNames[Unrest]), false, true);
            Header(CivicUnrest.View.Origin + "  " + (demandIndex + 1) + " / " + pages.Length, L.T("시위 요구사항 · 개선 현황"), false, "");
            if (pages.Length > 1) Row(35, new string[] { L.T("이전"), L.T("다음") }, new string[] { "b", "b" }, new MouseEventHandler[] { delegate { demandIndex--; Render(); }, delegate { demandIndex++; Render(); } });
            OpenBody(); Prose(pages[demandIndex]); CloseBody();
        }

        private string RegionName(int index)
        {
            CityView view = CivicSimulation.View;
            return index < 0 ? L.T("시 전체") : index < view.Regions.Length && view.Regions[index] != null ? view.Regions[index].Name : L.T("집계 중");
        }

        private RegionView RegionAt(int index)
        {
            CityView view = CivicSimulation.View;
            return index < 0 ? view.All : index < view.Regions.Length ? view.Regions[index] : null;
        }

        private int NextRegion(int from, int step)
        {
            RegionView[] all = CivicSimulation.View.Regions;
            for (int i = 0; i <= all.Length; i++)
            {
                from += step;
                if (from >= all.Length) from = -1; else if (from < -1) from = all.Length - 1;
                if (from < 0 || all[from] != null) return from;
            }
            return -1;
        }

        private bool CanStage()
        {
            RegionView area = RegionAt(eventRegion);
            return CivicSimulation.View.HasCityHall && area != null && area.Residents > 0;
        }

        private void BuildCalm(UnrestView u)
        {
            Sheet(390, L.T(TabNames[Unrest]), false, false);
            Header("", L.T("진행 중인 시위 없음"), false, "");
            UIButton[] row = Row(35, new string[] { L.T("시위 발생"), L.T("폭동 발생") }, new string[] { "b", "b" }, new MouseEventHandler[] {
                delegate { CivicUnrest.RequestEvent(CivicSimulation.View.Generation, eventRegion, false); }, delegate { CivicUnrest.RequestEvent(CivicSimulation.View.Generation, eventRegion, true); } });
            row[0].isEnabled = row[1].isEnabled = CanStage();
            row[0].tooltip = L.T("현재 조회 지역에서 수동 발생 · 행복도/빈도 조건 무시 · 48 게임 시간 유지");
            row[1].tooltip = L.T("시위를 폭동으로 전환하거나 새 폭동 발생 · 실제 건물/도로 피해 · 경찰 도착 후 진압 필요");
            foot -= 30;
            Paper.Link(inner, "‹", X, foot, 30, 28, 20, Paper.Ink, delegate { eventRegion = NextRegion(eventRegion, -1); Render(); });
            Paper.Link(inner, "›", X + W - 30, foot, 30, 28, 20, Paper.Ink, delegate { eventRegion = NextRegion(eventRegion, 1); Render(); });
            Paper.Text(inner, RegionName(eventRegion), X + 32, foot + 4, W - 64, 15, Paper.Ink, Paper.Bold | Paper.Center | Paper.OneLine);
            foot -= 20;
            Paper.Text(inner, L.T("수동 발생 지역: ").Trim(' ', ':', '：'), X, foot, W, 13, Paper.Ink2, Paper.OneLine);
            Paper.Fill(inner, X, foot - 6, W, 1, Paper.Rule);
            foot -= 10;
            OpenBody(); Line(u.Text, 14, Paper.Ink, 0); CloseBody();
        }

        // ---- Happiness ----
        private string HappyText()
        {
            CityView view = CivicSimulation.View;
            string text = "";
            switch (page)
            {
                case Page.Region:
                case Page.Trend:
                    RegionView area = RegionAt(region);
                    text = region + "/" + RegionName(region) + "/" + CivicSimulation.TrendRevision() + "/" + view.CensusUpdatedUtc.Ticks + "/" + (area == null ? "" : area.Residents + "/" + area.Score + "/" + area.Trust);
                    return text;
                case Page.Grade:
                    StandingView s = CivicSimulation.Standing();
                    return s.Reviews.Length + "/" + s.Available + "/" + s.Current.Grade + s.Current.Score.ToString("0") + "/" + s.HoursLeft.ToString("0");
                case Page.Records:
                    return incidents + "/" + recordIndex + "/" + region + "/" + CivicSimulation.ReportsRevision(!incidents);
                case Page.Admin:
                    text = view.CityHall + view.Selected + view.SelectedName + view.CanAssign + view.Registered + view.HasCityHall + view.SelectedDistrict + (view.Selected == observed) + view.Status;
                    foreach (RegionView r in view.Regions) if (r != null) text += r.Name + r.Office + r.OfficeId + ";";
                    return text;
            }
            text = view.CityScore + "/" + view.HasCityHall + mapVisible + visitorsVisible + CivicStanding.UnseenGrade + CivicSimulation.TrendRevision();
            foreach (RegionView r in view.Regions) if (r != null) text += r.Name + r.Score.ToString("0.0") + r.Trust + (r.OfficeId != 0) + ";";
            return text;
        }

        private static string Score(double value) { return double.IsNaN(value) ? "–" : (Math.Floor(value * 10) / 10).ToString("0.0"); }

        private UISprite[] Bars(UIComponent parent, TrendPoint[] points, float x, float top, float w, float h)
        {
            UISprite[] bars = new UISprite[points.Length];
            Paper.Fill(parent, x, top + h, w, 1, Paper.Ink);
            float slot = w / 25;
            for (int i = 0; i < points.Length; i++)
            {
                double age = (points[i].Time - points[points.Length - 1].Time) / (double)GameClock.DayTicks; // -1 .. 0
                float height = Mathf.Max(1, (float)Math.Max(0, Math.Min(100, points[i].Score)) / 100 * h);
                bars[i] = Paper.Fill(parent, x + (float)(age + 1) * (w - slot), top + h - height, slot - 2, height, points[i].Score < 40 ? Paper.Red : Paper.Ink);
            }
            return bars;
        }

        private void BuildCity()
        {
            CityView view = CivicSimulation.View;
            Sheet(PaperH, L.T(TabNames[Happy]), false, false);
            Header(view.CityName, L.T("도시 행복도   ").Trim(), false, "");
            string help = L.T("도움말");
            float hw = Mathf.Min(90, Paper.Measure(help, 0, 13, Paper.OneLine).x + 14), hx = X + W - hw;
            Paper.Link(inner, help, hx, 12, hw, 24, 13, Paper.Blue, delegate { ToggleHelp(); });
#if DEV
#if CP_AI_EXPERIMENT
            // Restore this paused experiment only through an explicit build symbol.
            Paper.Link(inner, "AI", hx - 34, 12, 32, 24, 13, Paper.Red, delegate {
                if (aiTest == null) { aiTest = (DevAiPanel)GetUIView().AddUIComponent(typeof(DevAiPanel)); aiTest.Initialize(); }
                else if (aiTest.isVisible) { aiTest.Hide(); return; }
                aiTest.Select(shownDoc[Complaints]); aiTest.Show(); aiTest.BringToFront();
            });
#endif
#endif
            string grade = CivicStanding.UnseenGrade.Length > 0 ? L.T("평가") + " " + CivicStanding.UnseenGrade : L.T("평가");
            UIButton[] low = Row(33, new string[] { L.T("지도") + ": " + L.T(mapVisible ? "켜짐" : "꺼짐"), L.T("방문자") + ": " + L.T(visitorsVisible ? "켜짐" : "꺼짐"), L.T("행정청 변경") }, new string[] { mapVisible ? "go" : "b", visitorsVisible ? "go" : "b", "b" },
                new MouseEventHandler[] { delegate { mapVisible = !mapVisible; Render(); }, delegate { visitorsVisible = !visitorsVisible; Render(); }, delegate { page = Page.Admin; Render(); } });
            low[0].tooltip = L.T("주요 피해 도로 최대 12곳과 담당 행정청 표시 · 표식 클릭으로 민원 열기");
            low[1].tooltip = L.T("이 모드가 보낸 행정청 방문자 표시 · 표식을 누르면 따라갑니다");
            live.Add(delegate { if (mapVisible) low[0].tooltip = MapStatus(); if (visitorsVisible) low[1].tooltip = VisitorStatus(); });
            Row(33, new string[] { L.T("추이 보기"), grade, L.T("기록") }, new string[] { "b", CivicStanding.UnseenGrade.Length > 0 ? "go" : "b", "b" },
                new MouseEventHandler[] { delegate { region = -1; page = Page.Trend; Render(); }, delegate { page = Page.Grade; Render(); }, delegate { region = -1; recordIndex = 0; recordText = null; page = Page.Records; Render(); } });
            string again = L.T("다시 집계"); float aw = Mathf.Min(120, Paper.Measure(again, 0, 13, Paper.OneLine).x + 12);
            foot -= 20;
            UILabel status = Paper.Text(inner, CensusText(), X, foot + 1, W - aw - 6, 13, Paper.Ink2, Paper.OneLine);
            Live(status, 13, Paper.OneLine, delegate { return CensusText(); });
            Paper.Link(inner, again, X + W - aw, foot - 2, aw, 22, 13, Paper.Blue, delegate { CivicSimulation.Refresh(); });
            foot -= 6;

            float top = bodyTop + 9;
            TrendPoint[] points = CivicSimulation.Trend(-1);
            UILabel number = Paper.Text(inner, double.IsNaN(view.CityScore) ? "–" : Math.Floor(view.CityScore).ToString("0"), X, top - 6, 86, 46, view.CityScore < 40 ? Paper.Red : Paper.Ink, Paper.Bold | Paper.OneLine);
            float nx = X + Mathf.Min(86, Paper.Measure(number.text, 0, 46, Paper.Bold | Paper.OneLine).x) + 8;
            Paper.Text(inner, (double.IsNaN(view.CityScore) ? L.T("집계 대상 없음") : Happiness.Level(view.CityScore)) + "\n" + HappinessTrend.Summary(points), nx, top, X + W - 134 - nx, 13, Paper.Ink, 0);
            Bars(inner, points, X + W - 124, top, 124, 44);
            bodyTop = top + 54;

            OpenBody(); y = 0;
            Paper.Text(body, L.T("지구"), 0, 0, 100, 13, Paper.Ink2, Paper.OneLine);
            Paper.Text(body, L.T("행복도"), 170, 0, 76, 13, Paper.Ink2, Paper.OneLine | Paper.Right);
            Paper.Text(body, L.T("신뢰"), 250, 0, 60, 13, Paper.Ink2, Paper.OneLine | Paper.Right);
            y = 19; Rule();
            DistrictRow(-1, view.All, view.CityScore);
            for (int i = 0; i < view.Regions.Length; i++) if (view.Regions[i] != null) DistrictRow(i, view.Regions[i], view.Regions[i].Score);
            CloseBody();
        }

        private void DistrictRow(int index, RegionView area, double score)
        {
            Paper.RowHit(body, 0, y, W, 28, delegate { region = index; page = Page.Region; Render(); }).tooltip = L.T("이 지역의 불만 항목 보기");
            Paper.Text(body, RegionName(index), 0, y + 5, 104, 14, Paper.Ink, Paper.OneLine).isInteractive = false;
            bool low = score < 40;
            Paper.Fill(body, 110, y + 10, 92, 8, Paper.Track);
            if (!double.IsNaN(score)) Paper.Fill(body, 110, y + 10, Mathf.Max(1, (float)score * .92f), 8, low ? Paper.Red : Paper.Ink);
            Paper.Text(body, Score(score), 204, y + 5, 42, 14, low ? Paper.Red : Paper.Ink, Paper.Bold | Paper.Right | Paper.OneLine);
            Paper.Text(body, index < 0 ? "" : area != null && area.OfficeId != 0 ? area.Trust.ToString() : "–", 250, y + 5, 60, 14, Paper.Ink, Paper.Right | Paper.OneLine);
            y += 28; Rule();
        }

        private string CensusText()
        {
            CityView view = CivicSimulation.View;
            return view.Scanning ? L.T("집계 ") + view.ScanProgress + "%" : L.T("갱신 ") + view.CensusUpdatedUtc.ToLocalTime().ToString("HH:mm:ss");
        }

        private static readonly string[] categories = { "주거·환경", "기반시설·교통", "보건·안전", "고용·교육", "상업·물류" };
        private static readonly int[][] categoryReasons = {
            new int[] { 8, 0, 1, 4, 16, 25 }, new int[] { 3, 2, 15, 17, 18 }, new int[] { 6, 11, 13, 5, 12, 14 },
            new int[] { 9, 10, 7, 22, 23 }, new int[] { 19, 20, 21, 24 }
        };

        private void BuildRegion()
        {
            RegionView area = RegionAt(region);
            double score = area == null ? double.NaN : region < 0 ? CivicSimulation.View.CityScore : area.Score;
            Sheet(PaperH, L.T(TabNames[Happy]), false, true);
            Header(area == null ? L.T("시민을 집계하고 있습니다…") : area.Residents.ToString("N0") + L.T("명") + " · " + L.T("난이도 ") + Difficulty.Level + L.T(" / 5  ·  행복도 감점 ").Replace("  ", " ") + Difficulty.PenaltyScale.ToString("0.##") + L.T("배"), RegionName(region), false, "");
            Row(33, new string[] { L.T("이전 구"), L.T("추이 보기"), L.T("다음 구") }, new string[] { "b", "b", "b" }, new MouseEventHandler[] {
                delegate { region = NextRegion(region, -1); Render(); }, delegate { page = Page.Trend; Render(); }, delegate { region = NextRegion(region, 1); Render(); } });
            OpenBody();
            if (area == null) { Line(L.T("완료된 결과를 표시합니다."), 14, Paper.Ink, 0); CloseBody(); return; }
            List<string[]> rows = new List<string[]>();
            rows.Add(Pair(L.T("행복도"), double.IsNaN(score) ? L.T("집계 대상 없음") : Score(score) + " · " + Happiness.Level(score)));
            if (region >= 0) rows.Add(Pair(L.T("담당"), (area.OfficeTransferred ? area.ServiceOffice + " · " + area.TransferStage : area.Office) + (area.OfficeId != 0 ? L.T(" · 구청 신뢰 ") + area.Trust + "/100" : "")));
            rows.Add(Pair(L.T("건물"), (L.T("경고 ") + area.WarningBuildings.ToString("N0") + L.T("   ·   심각 ") + area.SevereBuildings.ToString("N0") + L.T("   ·   버려짐 ") + area.Abandoned.ToString("N0")).Replace("   ", " ")));
            if (region < 0 && area.Unlocated > 0) rows.Add(Pair(L.T(" · 거주지 미확인 ").Trim(' ', '·'), area.Unlocated.ToString("N0") + L.T("명")));
            Table(rows);
            y += 6;
            Cells(L.T("불만 항목"), L.T("경고"), L.T("심각"), L.T("감점"), Paper.Ink2, Paper.Ink2, 13, 0);
            for (int k = 0; k < categories.Length; k++)
            {
                double sum = 0;
                foreach (int reason in categoryReasons[k]) sum += Happiness.Penalty(reason, area.Affected, area.Severe, area.Residents);
                y += 5;
                Cells(L.In(categories[k], L.Current), "", "", "−" + sum.ToString("0.0"), Paper.Ink, Paper.Ink, 14, Paper.Bold);
                foreach (int reason in categoryReasons[k])
                {
                    int affected = area.Affected[reason], severe = area.Severe[reason]; double cost = Happiness.Penalty(reason, area.Affected, area.Severe, area.Residents);
                    UIButton row = Paper.RowHit(body, 0, y, W, 24, null);
                    row.tooltip = ReasonTip(reason, affected, severe, area.Residents) + (reason == 10 ? ComplaintGuide.SchoolDetail(area.Schools) : ComplaintRules.Labor(reason) && RegionAt(-1) != null ? ComplaintGuide.JobDetail(RegionAt(-1).Seekers, RegionAt(-1).Openings) : "");
                    Cells(reason == 3 ? L.T("전기·수도 등 기반시설") : Happiness.Reasons[reason], Math.Max(0, affected - severe).ToString("N0"), severe.ToString("N0"), cost == 0 ? "0" : "−" + cost.ToString("0.0"),
                        affected > 0 ? Paper.Ink : Paper.Ink2, severe > 0 ? Paper.Red : affected > 0 ? Paper.Ink : Paper.Ink2, 13, 0);
                }
            }
            y += 6;
            Line(L.T("버려진 건물 추가 감점  −") + Happiness.AbandonmentPenalty(area.Abandoned, area.Buildings).ToString("0.0") + L.T("점"), 13, Paper.Ink2, 0);
            Line(L.T("경고와 심각은 사람 수이며 서로 겹치지 않습니다. 도시 점수는 지구 점수의 평균입니다."), 13, Paper.Ink2, 0);
            CloseBody();
        }

        // Seekers against vacancies for the whole city, by schooling, with the remedy above when the difficulty allows it.
        private void Jobs(ComplaintView c)
        {
            if (ComplaintGuide.Help > 1) { Line(c.JobAdvice, 14, Paper.Ink, 0); y += 4; }
            JobRow(L.T("학력 (도시 전체)"), L.T("구직"), L.T("빈자리"), Paper.Ink2, Paper.Ink2);
            for (int i = 0; i < c.Seekers.Length; i++)
                JobRow(L.T(ComplaintGuide.JobLevels[i]), c.Seekers[i].ToString("N0"), c.Openings[i].ToString("N0"), Paper.Ink, c.Seekers[i] > c.Openings[i] ? Paper.Red : Paper.Ink);
            y += 4;
        }
        private void JobRow(string name, string seeking, string open, Color32 ink, Color32 mark)
        {
            Paper.Text(body, name, 0, y + 3, 150, 13, ink, Paper.OneLine).isInteractive = false;
            Paper.Text(body, seeking, 152, y + 3, 76, 13, mark, Paper.Right | Paper.OneLine).isInteractive = false;
            Paper.Text(body, open, 230, y + 3, 80, 13, ink, Paper.Right | Paper.OneLine).isInteractive = false;
            y += 22; Rule();
        }

        private void Cells(string name, string warning, string severe, string penalty, Color32 ink, Color32 mark, float px, int style)
        {
            Paper.Text(body, name, 0, y + 3, 146, px, ink, style | Paper.OneLine).isInteractive = false;
            Paper.Text(body, warning, 148, y + 3, 50, px, ink, style | Paper.Right | Paper.OneLine).isInteractive = false;
            Paper.Text(body, severe, 200, y + 3, 48, px, mark, style | Paper.Right | Paper.OneLine).isInteractive = false;
            Paper.Text(body, penalty, 250, y + 3, 60, px, ink, style | Paper.Right | Paper.OneLine).isInteractive = false;
            y += 24; Rule();
        }

        private static string ReasonTip(int reason, int affected, int severe, int residents)
        {
            string tip = Happiness.Reasons[reason] + L.T(": 미충족/피해 ") + affected.ToString("N0") + L.T("명 중 심각 ") + severe.ToString("N0") + L.T("명") +
                (residents > 0 ? " · " + (100.0 * affected / residents).ToString("0.0") + "%" : "");
            if (reason == 17) tip += L.T("\n실제 대중교통 대기 시민 · 대기 카운터 64 이상 경고, 192 이상 또는 대기 포기 직전 심각 · 분 단위 시간 아님");
            if (reason == 2) tip += L.T("\n연결도로 교통 밀도 80 이상 경고 · 95 이상 심각 · 실제 통행속도 지표는 아님");
            if (reason == 4 || reason == 5) tip += L.T("\n건물 상태 판정: 불량 방향 60%부터 경고, 80%부터 심각입니다.");
            if (reason == 15) tip += L.T("\n완성된 운영 노선의 정류장·역 반경 800m (직선거리) · 낮/밤 전용 노선 인정");
            if (reason == 16) tip += L.T("\n운영 중인 공원 시설 반경 600m (직선거리) · 장식용 나무·빈 공원 구역 제외");
            if (reason >= 8 && reason < 13)
                tip += "\n" + new string[] { L.T("거주 가능한 완공 주택 필요 · 주거 상실은 심각"), L.T("학생을 제외한 청년·성인 중 실업이 이어진 사람만 집계 · 직장을 잃은 지 얼마 안 된 사람은 제외"),
                    L.T("해금된 교육단계의 학교 미배정이 3게임 시간 지속 · 기존 주민 학력은 제외"), L.T("의료 범위 밖 주택"), L.T("치안 범위 밖 주택") }[reason - 8];
            double weighted = affected + severe * 0.5;
            if (affected > 0) tip += L.T("\n환산 ") + weighted.ToString("N1") + (ComplaintRules.Labor(reason) ? L.T("명분 · 고용 세 항목은 비율에 비례하며 가장 큰 감점 하나만 적용") : ComplaintRules.Slow(reason) || reason >= 15 ? L.T("명분 · 완화 항목: 기본 2점 + 완화된 비율 감점") : L.T("명분 · 기본 12점 + 비율 감점")) + L.T("\n심각 인원은 1.5배 반영 · 종결 기준 이하 소수 피해는 비율에 따라 감점 축소");
            return tip;
        }

        private void BuildTrend()
        {
            RegionView area = RegionAt(region);
            double score = region < 0 ? CivicSimulation.View.CityScore : area == null ? double.NaN : area.Score;
            TrendPoint[] points = CivicSimulation.Trend(region);
            Sheet(PaperH, L.T(TabNames[Happy]), false, true);
            Header(RegionName(region), L.T("행복도 추이"), false, "");
            Row(35, new string[] { L.T("이전 구"), L.T("다음 구") }, new string[] { "b", "b" }, new MouseEventHandler[] { delegate { region = NextRegion(region, -1); Render(); }, delegate { region = NextRegion(region, 1); Render(); } });
            OpenBody();
            float w = Paper.Measure(Score(score), 0, 26, Paper.Bold | Paper.OneLine).x + 4;
            Paper.Text(body, Score(score), 0, y, w, 26, score < 40 ? Paper.Red : Paper.Ink, Paper.Bold | Paper.OneLine);
            Paper.Text(body, HappinessTrend.Summary(points), w + 8, y + 9, W - w - 8, 14, Paper.Ink, Paper.OneLine);
            y += 44;
            for (int i = 0; i < 3; i++)
            {
                Paper.Text(body, (100 - i * 50).ToString(), 0, y + i * 65 - 8, 26, 13, Paper.Ink2, Paper.Right | Paper.OneLine);
                if (i < 2) Paper.Fill(body, 32, y + i * 65, W - 32, 1, Paper.Rule);
            }
            UISprite[] bars = Bars(body, points, 32, y, W - 32, 130);
            for (int i = 0; i < bars.Length; i++) { bars[i].isInteractive = true; Paper.Wheel(bars[i]); bars[i].tooltip = new DateTime(points[i].Time).ToString("MM-dd HH:mm") + " · " + points[i].Score.ToString("0.0") + L.T("점"); }
            y += 134;
            Paper.Text(body, L.T("24시간 전"), 32, y, 130, 13, Paper.Ink2, Paper.OneLine); Paper.Text(body, L.T("최근 집계"), W - 130, y, 130, 13, Paper.Ink2, Paper.Right | Paper.OneLine);
            y += 24;
            Prose(HappinessTrend.Details(points));
            CloseBody();
        }

        private void BuildGrade()
        {
            StandingView v = CivicSimulation.Standing();
            CivicStanding.UnseenGrade = "";
            Sheet(PaperH, L.T(TabNames[Happy]), false, true);
            Review last = v.Reviews.Length > 0 ? v.Reviews[v.Reviews.Length - 1] : null, shown = last ?? v.Current;
            Header(last == null ? "" : new DateTime(last.Ended).ToString("yyyy-MM-dd"), L.T("행정 평가"), false, "");
            OpenBody();
            if (!v.Available) { Line(CivicStanding.Error, 14, Paper.Ink, 0); CloseBody(); return; }
            string left = L.T("다음 평가까지 ") + v.HoursLeft.ToString("0") + L.T(" 게임 시간"), soon = L.T("진행 중인 7일 예상: ") + v.Current.Grade + " (" + v.Current.Score.ToString("0") + L.T("점)");
            if (last == null)
            {
                Line(L.T("아직 행정 평가가 없습니다. 게임 7일마다 행복도, 민원 처리율, 구청 신뢰, 평온을 종합해 S~D 등급을 매깁니다."), 14, Paper.Ink, 0);
                Line(soon, 13, Paper.Ink2, 0); Line(left, 13, Paper.Ink2, 0);
            }
            else
            {
                if ("SABCD".IndexOf(last.Grade, StringComparison.Ordinal) >= 0 && last.Grade.Length == 1) Paper.Picture(body, "grade." + last.Grade, 4, y - 4, 72, 72);
                Paper.Text(body, last.Score.ToString("0") + L.T("점 · 지난 7일"), 92, y + 2, W - 92, 18, Paper.Ink, Paper.Bold | Paper.OneLine);
                Paper.Text(body, soon, 92, y + 28, W - 92, 13, Paper.Ink2, Paper.OneLine); Paper.Text(body, left, 92, y + 46, W - 92, 13, Paper.Ink2, Paper.OneLine);
                y += 72;
            }
            y += 3; Rule();
            string[] names = { L.T("행복도"), L.T("민원 처리율"), L.T("구청 신뢰"), L.T("평온 (시위·폭동·강행)") }, weights = { "40%", "25%", "20%", "15%" };
            double[] parts = { shown.Happiness, shown.Handling, shown.Trust, shown.Calm };
            for (int i = 0; i < 4; i++)
            {
                Paper.Text(body, names[i], 0, y + 3, 176, 14, Paper.Ink, Paper.OneLine);
                Paper.Text(body, weights[i], 180, y + 4, 60, 13, Paper.Ink2, Paper.Right | Paper.OneLine);
                Paper.Text(body, parts[i].ToString("0"), 250, y + 3, 60, 14, parts[i] < 45 ? Paper.Red : Paper.Ink, Paper.Bold | Paper.Right | Paper.OneLine);
                y += 25; Rule();
            }
            y += 5;
            Line(L.T("민원 접수 ") + shown.Opened + L.T(" · 해결 ") + shown.Resolved + L.T(" · 기한 초과 ") + shown.Missed + L.T(" · 시위 ") + shown.Protests + L.T(" · 폭동 ") + shown.Riots + L.T(" · 강행한 시설 ") + shown.Enforced, 13, Paper.Ink2, 0);
            Line(L.T(StandingRules.Advice(shown)), 14, Paper.Ink, 0);
            if (v.Reviews.Length > 0)
            {
                y += 4; Line(L.T("지난 평가 (오래된 것 → 최근)"), 13, Paper.Ink2, 0);
                for (int i = 0; i < v.Reviews.Length; i++)
                {
                    Review r = v.Reviews[i];
                    UILabel g = Paper.Text(body, r.Grade, i * 25, y, 24, 17, r.Grade == "D" ? Paper.Red : Paper.Ink, Paper.Bold | Paper.Center | Paper.OneLine);
                    g.isInteractive = true; Paper.Wheel(g); g.tooltip = new DateTime(r.Ended).ToString("yyyy-MM-dd") + " · " + r.Score.ToString("0") + L.T("점");
                }
                y += 26;
            }
            CloseBody();
        }

        private void BuildRecords()
        {
            string[] pages = incidents ? CivicSimulation.Reports() : CivicSimulation.History(region);
            int[] reasons = incidents ? new int[0] : CivicSimulation.HistoryReasons(region);
            // A new record goes to the front: stay on the one being read.
            int kept = recordText == null ? -1 : Array.IndexOf(pages, recordText);
            if (kept >= 0) recordIndex = kept;
            if (pages.Length > 0) recordIndex = (recordIndex % pages.Length + pages.Length) % pages.Length;
            recordText = pages.Length == 0 ? null : pages[recordIndex];
            Sheet(PaperH, L.T(TabNames[Happy]), false, true);
            Header(pages.Length == 0 ? "" : recordIndex + 1 + " / " + pages.Length, L.T("기록"), false, "");
            for (int i = 0; i < 2; i++)
            {
                bool second = i == 1;
                Paper.Button(inner, L.T(second ? "시위 · 폭동" : "민원 이력"), X + i * 155, bodyTop + 8, 155, 28, incidents == second ? "go" : "b", delegate { incidents = second; recordIndex = 0; recordText = null; Render(); });
            }
            bodyTop += 38;
            if (pages.Length > 1) Row(35, new string[] { L.T("이전"), L.T("다음") }, new string[] { "b", "b" }, new MouseEventHandler[] { delegate { recordIndex--; recordText = null; Render(); }, delegate { recordIndex++; recordText = null; Render(); } });
            OpenBody();
            if (pages.Length == 0) Line(incidents ? L.T("아직 종료된 사건이 없습니다.") : L.T("이 지역의 해결된 민원이 없습니다.\n\n업데이트 이후 해결한 생활 민원부터 기록됩니다."), 14, Paper.Ink, 0);
            else
            {
                string text = pages[recordIndex]; int cut = text.IndexOf('\n');
                string title = cut < 0 ? text : text.Substring(0, cut);
                bool art = recordIndex < reasons.Length;
                float top = y;
                if (art) Paper.Art(body, reasons[recordIndex].ToString(), 0, y, 118);
                UILabel head = Paper.Text(body, title, art ? 130 : 0, y, art ? W - 130 : W, 16, Paper.Ink, Paper.Bold);
                y = Mathf.Max(top + (art ? 96 : 0), y + Paper.Height(head) + 4);
                if (cut >= 0) Prose(text.Substring(cut).Trim('\n'));
                y += 4; Line(L.T(incidents ? "최근 20건" : "전체 최근 100건"), 13, Paper.Ink2, 0);
            }
            CloseBody();
        }

        private void Assign(int action)
        {
            CityView view = CivicSimulation.View;
            if (view.Selected != observed) return;
            CivicSimulation.Enqueue(view, action);
        }

        private void BuildAdmin()
        {
            CityView view = CivicSimulation.View;
            bool selected = view.Selected != 0 && view.Selected == observed;
            Sheet(PaperH, L.T(TabNames[Happy]), false, true);
            Header(L.T("시청 ") + L.T(view.HasCityHall ? "지정됨" : "미지정") + L.T(" · 구청 ") + view.AssignedOffices + "/" + view.RequiredOffices, L.T("시청 · 구청 변경"), false, "");
            Row(35, new string[] { L.T("지정 해제") }, new string[] { "b" }, new MouseEventHandler[] { delegate { Assign(2); } })[0].isEnabled = selected && view.CanAssign && view.Registered;
            UIButton[] row = Row(35, new string[] { L.T("시청으로 지정"), L.T("구청으로 지정") }, new string[] { view.HasCityHall ? "b" : "go", view.HasCityHall ? "go" : "b" }, new MouseEventHandler[] { delegate { Assign(0); }, delegate { Assign(1); } });
            row[0].isEnabled = selected && view.CanAssign;
            row[1].isEnabled = selected && view.CanAssign && view.HasCityHall && view.SelectedDistrict != 0 && view.Selected != view.CityHallId;
            RegionView place = view.Regions[view.SelectedDistrict];
            string name = selected ? view.SelectedName + (place == null ? "" : " · " + place.Name) : L.T("건물을 선택하세요.");
            foot -= 24;
            Paper.Text(inner, L.T("선택한 건물"), X, foot + 1, 104, 13, Paper.Ink2, Paper.OneLine);
            Paper.Text(inner, name, X + 108, foot, W - 108, 14, Paper.Ink, Paper.Bold | Paper.OneLine);
            Paper.Fill(inner, X, foot - 5, W, 1, Paper.Rule);
            foot -= 8;
            OpenBody();
            Line(L.T("지도에서 변경할 건물을 선택한 뒤 아래 버튼을 누르세요.\n구청은 해당 일반 지구 안의 건물을 선택해야 합니다."), 14, Paper.Ink, 0);
            Line(view.Status, 13, Paper.Ink2, 0); y += 4;
            List<string[]> rows = new List<string[]>();
            rows.Add(Pair(L.T("시청"), view.CityHall));
            for (int i = 1; i < view.Regions.Length; i++) if (view.Regions[i] != null) rows.Add(Pair(view.Regions[i].Name, view.Regions[i].Office));
            Table(rows);
            CloseBody();
        }

        // ---- Help ----
        private void ToggleHelp()
        {
            if (helpWindow != null) { UnityEngine.Object.Destroy(helpWindow.gameObject); helpWindow = null; return; }
            ShowHelp(null);
        }

        private void RebuildHelp() { if (helpWindow != null) ShowHelp(null); }

        private void ShowHelp(Vector3? at)
        {
            if (helpWindow != null) UnityEngine.Object.Destroy(helpWindow.gameObject);
            string[] pages = HelpText.Pages();
            helpIndex = Math.Max(0, Math.Min(helpIndex, pages.Length - 1));
            helpWindow = (UIPanel)ui.AddUIComponent(typeof(UIPanel));
            helpWindow.name = "CivicPressureHelp";
            const float w = 520, h = 600;
            float end;
            UIPanel sheet = Paper.Board(helpWindow, w, h, Paper.Slate, L.T("도움말"), out end);
            UIDragHandle handle = helpWindow.AddUIComponent<UIDragHandle>();
            Paper.Place(handle, end, 0, w - end - 40, 36); handle.target = helpWindow;
            Paper.Link(helpWindow, "×", w - 35, 3, 30, 30, 20, Paper.TopInk, delegate { ToggleHelp(); }).tooltip = L.T("닫기");
            string text = pages[helpIndex]; int cut = text.IndexOf("\n\n", StringComparison.Ordinal);
            string title = cut < 0 ? text : text.Substring(0, cut);
            Paper.Text(sheet, helpIndex + 1 + " / " + pages.Length, 20, 13, 462, 13, Paper.Ink2, Paper.OneLine);
            Paper.Text(sheet, title, 20, 30, 462, 21, Paper.Ink, Paper.Bold | Paper.OneLine);
            Paper.Fill(sheet, 20, 62, 462, 2, Paper.Ink);
            UIScrollablePanel scroll = Paper.Scroll(sheet, 20, 66, 464, 430);
            UILabel label = Paper.Text(scroll, cut < 0 ? "" : text.Substring(cut + 2), 0, 8, 460, 14, Paper.Ink, 0);
            Paper.Bar(scroll, 486, 70, 422, Paper.Height(label) + 16);
            Paper.Button(sheet, L.T("이전"), 20, 503, 226, 35, "b", delegate { helpIndex--; ShowHelp(helpWindow.relativePosition); }).isEnabled = helpIndex > 0;
            Paper.Button(sheet, L.T("다음"), 256, 503, 226, 35, "b", delegate { helpIndex++; ShowHelp(helpWindow.relativePosition); }).isEnabled = helpIndex < pages.Length - 1;
            helpWindow.relativePosition = at.HasValue ? at.Value : new Vector3(Mathf.Round((Paper.ViewSize.x - helpWindow.width) / 2), Mathf.Max(0, Mathf.Round((Paper.ViewSize.y - helpWindow.height) / 2)));
            helpWindow.BringToFront();
        }
    }
}
