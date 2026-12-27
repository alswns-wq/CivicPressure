namespace CivicPressure
{
    internal static class ComplaintGuide
    {
        private static readonly string[] Texts = {
            "건물에 오염·오염수 경고가 있습니다.\n취수원 오염과 주변 오염원을 확인하세요.",
            "집·직장·방문지 중 한 곳에 소음 경고가 있습니다.\n문제 장소로 이동한 뒤 소음 정보 보기에서 원인을 찾아 피해 건물과 소음원의 간격을 조정하세요.",
            "건물 접근 도로의 교통 밀도가 높습니다.\n문제 도로의 교차로·우회로·대중교통을 점검하세요.",
            "건물에 전기·수도·하수·난방 중 공급 경고가 있습니다.\n건물의 실제 경고를 확인하고 해당 공급량과 연결을 복구하세요.",
            "건물의 쓰레기 적체량이 기준을 넘었습니다.\n처리 시설의 가동·여유 용량과 수거 차량의 도로 접근을 확인하세요.",
            "같은 건물의 범죄 상태가 3게임 시간 이상 지속 관찰됐습니다.\n경찰차의 가용량과 현장 접근·정체를 확인하세요.",
            "같은 시민의 건강 문제가 병원 치료 밖에서 3게임 시간 이상 지속 관찰됐습니다.\n의료 수용량·접근과 오염수·소음 등 건강 악화 원인을 확인하세요.",
            "건물에 높은 세금 경고가 있습니다.\n해당 구역 유형의 세율과 적용 정책을 확인하세요.",
            "거주 가능한 집이 없는 시민이 3게임 시간 이상 관찰됐습니다. 빈 폐건물의 개수가 아니라 실제 시민의 거주 상태를 집계합니다.\n1. 문제 장소에서 해당 주택의 경고와 상태를 확인하세요.\n2. 전기·수도·도로 등 원인을 해결한 뒤 필요하면 재건하세요.\n3. 입주할 주거지가 있는지 확인하고 다음 집계를 기다리세요. 빈 폐건물만 철거해도 해결되는 것은 아닙니다.",
            "비학생 청년·성인이 실업 상태입니다.\n민원 서류에서 학력별 구직자와 빈자리를 비교하고, 모자라는 학력의 일자리를 늘리세요. 채용에는 시간이 걸릴 수 있습니다.",
            "해금된 교육단계의 취학 대상이 학교에 배정되지 않은 상태로 3게임 시간 이상 관찰됐습니다. 기존 주민의 학력이나 학교까지의 거리는 판정하지 않습니다.\n1. 필요한 교육단계(초등학교·고등학교·대학교)를 확인하세요.\n2. 해당 단계 학교의 운영·정원·실제 학생 수를 비교하세요. 다른 단계의 빈자리는 대신 쓸 수 없습니다.\n3. 통학 연결을 점검하고 배정·다음 집계가 갱신될 때까지 기다리세요. 가까운 학교를 짓는 것만으로 즉시 종결되지는 않습니다.",
            "거주 중인 주택에서 게임의 의료 서비스 수치가 0입니다.\n의료 시설의 가동 상태와 해당 주택까지의 서비스 범위를 확인하세요.",
            "거주 중인 주택에서 게임의 치안 서비스 수치가 0입니다.\n경찰서의 가동 상태와 해당 주택까지의 서비스 범위를 확인하세요.",
            "건물에 시신 수거 경고가 있습니다. 같은 구에서 두 곳 이상 대기하거나 한 곳에서 6게임 시간 대기하면 심각으로 표시합니다.\n표시된 건물과 영구차의 접근 경로, 묘지·화장장의 가동 상태를 확인하세요.",
            "거주 중인 주택의 진입 지점에 소방 서비스가 닿지 않거나, 같은 건물에서 화재가 3게임 시간 지속됐습니다.\n문제 장소에서 소방 범위와 소방차의 접근 경로를 확인하세요.",
            "집 주변 800m 안에서 유효한 노선 정류장을 찾지 못했습니다. 평면거리 기준입니다.\n가까운 정류장과 실제 운행 가능한 노선 연결을 확인하세요.",
            "집 주변 600m 안에서 운영 중인 공원을 찾지 못했습니다. 평면거리 기준입니다.\n주거지 가까이에 공원을 마련하고 운영 상태를 확인하세요.",
            "시민의 정류장 대기 상태와 대기 누적이 기준을 넘었습니다.\n해당 정류장의 배차·차량 용량·노선 정체를 확인하세요.",
            "건물에 도로 연결 단절 경고가 있습니다.\n건물 진입로와 도로망 연결을 복구하세요.",
            "사업장에 상품 부족 경고가 있습니다.\n상품 생산·수입과 화물 운송 경로를 확인하세요.",
            "사업장에 원자재·연료·투입물 부족 경고가 있습니다.\n필요 자원의 생산·수입·고갈 여부와 운송을 확인하세요.",
            "사업장에 상품 반출 경고가 있습니다.\n판매처·수출 연결과 화물 차량의 이동 경로를 확인하세요.",
            "사업장에 인력 부족 경고가 있습니다.\n민원 서류에서 학력별 구직자와 빈자리를 비교하고, 모자라는 인력을 늘리세요.",
            "사업장에 교육받은 인력 부족 경고가 있습니다.\n필요 학력과 근로자 학력을 비교하세요. 학교를 지어도 졸업·채용까지 시간이 필요합니다.",
            "상업 건물에 고객 부족 경고가 있습니다.\n상업 규모와 주변 수요·접근성을 확인하세요.",
            "건물에 침수 경고가 있습니다.\n수위·지형·물 흐름을 확인하고 침수 원인을 해소한 뒤 복구하세요.",
            "도시 통계와 무관하게 발생하는 기타 요구입니다.\n수락해 검토하거나 거절할 수 있습니다. 거절 자체의 불이익은 없습니다.",
            "주민이 주변 시설·도로 계획에 반대하고 있습니다.\n화면에 제시된 설명회·보상, 조건부 합의, 강행 또는 대상 철거 중 선택하고 합의 조건과 기한을 확인하세요.",
            "주민이 지역 서비스 개선을 건의했습니다.\n건의 내용의 대상과 이행 조건을 확인하고 수락한 경우 기한 안에 실제로 개선하세요."
        };
        // Which school level the unassigned students are missing, for example "초등학교 120명 · 고등학교 80명".
        private static readonly string[] SchoolNames = { "초등학교 {0}명", "고등학교 {0}명", "대학교 {0}명" };
        internal static string Schools(int[] gaps)
        {
            string text = "";
            for (int i = 0; gaps != null && i < gaps.Length; i++)
                if (gaps[i] > 0) text += (text.Length > 0 ? " · " : "") + string.Format(L.T(SchoolNames[i]), gaps[i].ToString("N0"));
            return text;
        }
        internal static string SchoolDetail(int[] gaps)
        {
            string text = Schools(gaps);
            return text.Length > 0 ? "\n" + L.T("미배정 학생") + ": " + text : "";
        }
        // Jobs. The game fills a vacancy from the whole city by schooling and never looks at the commute, so both sides are city totals.
        internal static readonly string[] JobLevels = { "무학력", "초졸", "고졸", "대졸" };
        private static readonly string[] JobsShort = {
            "도시 전체에 무학력 일자리가 {0}개 모자랍니다. 1레벨 공업·저밀도 상업이나 농업·임업을 늘리세요. 건물 레벨이 오르면 이런 자리는 줄어듭니다.",
            "도시 전체에 초졸 일자리가 {0}개 모자랍니다. 2레벨 공업·저밀도 상업이나 1레벨 오피스를 늘리세요.",
            "도시 전체에 고졸 일자리가 {0}개 모자랍니다. 오피스나 고밀도 상업을 늘리세요.",
            "도시 전체에 대졸 일자리가 {0}개 모자랍니다. 오피스를 늘리고 건물 레벨을 올리세요."
        };
        private static readonly string[] StaffShort = {
            "도시 전체에 일할 사람이 {0}명 모자랍니다. 주거지를 늘리세요.",
            "도시 전체에 초졸 인력이 {0}명 모자랍니다. 초등학교와 주거지를 늘리세요. 졸업까지 시간이 걸립니다.",
            "도시 전체에 고졸 인력이 {0}명 모자랍니다. 고등학교를 늘리세요. 졸업까지 시간이 걸립니다.",
            "도시 전체에 대졸 인력이 {0}명 모자랍니다. 대학교를 늘리세요. 졸업까지 시간이 걸립니다."
        };
        internal static int Unfilled(int jobs, int percent) { return jobs <= 0 ? 0 : (jobs * percent + 50) / 100; }
        // How many of "want" find no match of the same schooling in "have", and the level where most are missing.
        private static int Unmatched(int[] want, int[] have, out int total, out int spare, out int worst)
        {
            int missing = 0; total = 0; spare = 0; worst = 0;
            for (int i = 0; want != null && have != null && i < want.Length; i++)
            {
                int gap = want[i] - have[i]; total += want[i];
                if (gap > 0) missing += gap; else spare -= gap;
                if (gap > want[worst] - have[worst]) worst = i;
            }
            return missing;
        }
        internal static bool Hiring(int[] seekers, int[] openings, bool staff)
        {
            int total, spare, worst, missing = Unmatched(staff ? openings : seekers, staff ? seekers : openings, out total, out spare, out worst);
            return total > 0 && missing * 5 <= total;
        }
        internal static string Jobs(int[] seekers, int[] openings)
        {
            string text = "";
            for (int i = 0; seekers != null && openings != null && i < seekers.Length; i++)
                if (seekers[i] > 0 || openings[i] > 0)
                    text += (text.Length > 0 ? "\n" : "") + string.Format(L.T("{0}: 구직 {1}명 · 빈자리 {2}개"), L.T(JobLevels[i]), seekers[i].ToString("N0"), openings[i].ToString("N0"));
            return text;
        }
        internal static string JobDetail(int[] seekers, int[] openings)
        {
            string text = Jobs(seekers, openings);
            return text.Length > 0 ? "\n" + L.T("도시 전체 구직·빈자리") + "\n" + text : "";
        }
        internal static string JobAdvice(int[] seekers, int[] openings, bool staff)
        {
            int total, spare, worst, missing = Unmatched(staff ? openings : seekers, staff ? seekers : openings, out total, out spare, out worst);
            if (total == 0) return "";
            if (Hiring(seekers, openings, staff)) return L.T("도시 전체에 맞는 사람과 자리가 충분합니다. 채용을 기다리세요. 기한이 남아 있으면 그동안 멈춥니다.");
            int gap = staff ? openings[worst] - seekers[worst] : seekers[worst] - openings[worst];
            string text = string.Format(L.T(staff ? StaffShort[worst] : JobsShort[worst]), gap.ToString("N0"));
            if (spare * 2 >= missing) text += "\n" + string.Format(L.T(staff ? "학력이 다른 구직자 {0}명은 이 자리를 쉽게 채우지 못합니다." : "빈자리 {0}개는 요구 학력이 달라 쉽게 채워지지 않습니다."), spare.ToString("N0"));
            return text;
        }
        // How much help the difficulty gives: 2 criteria and remedy, 1 criteria only, 0 neither.
        internal static int Help { get { return Difficulty.Level >= 5 ? 0 : Difficulty.Level == 4 ? 1 : 2; } }
        internal static string[] Sections(ComplaintView c)
        {
            int index = c.Kind == ComplaintKind.Opposition ? 27 : c.Kind == ComplaintKind.Suggestion ? 28 : c.Odd ? 26 : c.Key % ComplaintRules.Slots;
            if (index < 0 || index >= Texts.Length) return new string[] { "", "" };
            string[] parts = L.T(Texts[index]).Split(new char[] { '\n' }, 2);
            if (c.JobAdvice.Length > 0) parts[1] = c.JobAdvice;
            return parts;
        }
    }
}
