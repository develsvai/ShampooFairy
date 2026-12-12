using UnityEngine;

namespace ShampooFairy.Mvp
{
    [RequireComponent(typeof(MvpMatch))]
    public sealed partial class MvpHud : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(22, 26, 49, 255);
        private static readonly Color Panel = new Color32(26, 31, 57, 244);
        private static readonly Color Slate = new Color32(53, 61, 94, 255);
        private static readonly Color Soft = new Color32(192, 205, 233, 255);
        private static readonly Color Mint = new Color32(111, 249, 212, 255);
        private static readonly Color Lilac = new Color32(201, 160, 255, 255);
        private static readonly Color Ice = new Color32(119, 224, 255, 255);
        private static readonly Color Peach = new Color32(255, 144, 126, 255);
        private static readonly Color Gold = new Color32(255, 210, 115, 255);
        private static readonly string[] Names = { "샴푸", "린스", "비누", "락스", "바이러스" };
        private static readonly string[] Skills = { "거품 실명", "감속 · 아군 가속", "2연타", "직격 제압", "포탈 생성" };
        private MvpMatch match;
        private string gameTitle;
        private Font font;
        private GUIStyle text;
        private GUIStyle sliderThumb;
        private GUIStyle SliderThumb => sliderThumb ??= new GUIStyle { fixedWidth = 18, fixedHeight = 38 };
        private Texture2D terrain;
        private const int MapWidth = MvpGrid.InfectionWidth * 2, MapHeight = MvpGrid.InfectionDepth * 2;
        private readonly Color32[] pixels = new Color32[MapWidth * MapHeight];
        private readonly int[] floor = new int[MapWidth * MapHeight];
        private readonly int[] rooms = new int[MvpGrid.Width * MvpGrid.Depth];
        private float lastMapTime = -1;
        private int fairies = 4, viruses = 1, portals = 3, charges = 5, role;
        private bool practice, newLayout = true, editing;

        private static float Scale => Mathf.Max(.01f, Mathf.Min(Screen.width / 1360f, Screen.height / 768f));
        private static float W => Screen.width / Scale;
        private static float H => Screen.height / Scale;
        private static Rect Brand => new Rect(20, 20, 232, 74);
        private static Rect FlatBadge => new Rect(20, 104, 232, 55);
        private static Rect Score => new Rect(W / 2 - 230, 20, 460, 74);
        private static Rect Map => new Rect(W - 236, 20, 216, 212);
        private static Rect Player(bool isVirus) => isVirus
            ? new Rect(20, H - 168, 276, 148) : new Rect(20, H - 118, 276, 98);
        private static Rect Controls => new Rect(W / 2 - 364, H - 102, 728, 82);
        private static Rect Options => new Rect(W - 214, H - 75, 194, 55);
        internal const float FlatZoom = 37;
        internal static Vector3 FlatPointerWorld(Vector2 mouse, Vector3 center) => new Vector3(
            center.x + (mouse.x / Scale - W / 2) / FlatZoom, 0,
            center.z + (mouse.y / Scale - H / 2) / FlatZoom);

        public static bool BlocksWorldInput(Vector2 mouse, bool isVirus = false, bool flat = true)
        {
            var p = new Vector2(mouse.x / Scale, (Screen.height - mouse.y) / Scale);
            return Brand.Contains(p) || Score.Contains(p) || Map.Contains(p) || (flat && FlatBadge.Contains(p)) ||
                   Player(isVirus).Contains(p) || Controls.Contains(p) || Options.Contains(p);
        }

        private void Awake()
        {
            match = GetComponent<MvpMatch>();
            gameTitle = Application.productName;
            font = Font.CreateDynamicFontFromOSFont(new[] {
                "Apple SD Gothic Neo", "AppleGothic", "Malgun Gothic", "Noto Sans CJK KR", "NanumGothic", "Arial Unicode MS"
            }, 18);
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
            if (terrain != null) Destroy(terrain);
            if (headingMarker != null) Destroy(headingMarker);
            if (virusFloor != null) Destroy(virusFloor);
        }

        private void OnGUI()
        {
            if (match == null) return;
            if (text == null) text = new GUIStyle { font = font, clipping = TextClipping.Clip };
            var before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            try
            {
                if (match.Running && match.FlatView && (Lan == null || LanGame || Lan.Stage == LanStage.Solo))
                    DrawVirusDimension();
                if (match.Lan != null && DrawLan()) return;
                if (match.Grid == null || match.Settings == null) return;
                var settings = match.MenuOpen || !match.Running;
                if (settings && !editing) ReadSetup();
                editing = settings;
                if (settings) DrawMenu();
                else if (match.RoundOver) DrawResult();
                else if (match.Selected != null) DrawPlay(match.Selected);
            }
            finally { GUI.matrix = before; }
        }

        private static int Role(MvpActor actor) => actor.IsVirus ? 4 : actor.Role;
        private static Color Accent(int index) => index == 4 ? Peach : MvpVisuals.FairyColors[index];
        private static string Clock(float time)
        {
            var seconds = Mathf.CeilToInt(Mathf.Max(0, time));
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        private void DrawPlay(MvpActor actor)
        {
            if (match.FirstPerson)
            {
                Card(Options);
                Center(Options.x, Options.y, Options.width, Options.height,
                    match.Captured ? "ESC   마우스 해제 · 설정" : "ESC   경기 설정", 16, Color.white);
            }
            else if (Button(Options, "ESC     경기 설정", false)) match.MenuOpen = true;
            if (Event.current.type != EventType.Repaint) return;
            DrawWorld(actor);
            var alive = 0;
            foreach (var p in match.Portals) if (p.Producing) alive++;
            Card(Brand);
            Label(39, 28, 194, 32, gameTitle, 23, Color.white, true);
            Label(40, 59, 193, 24, $"활성 포탈 {alive}   감염체 {match.Bugs.Count}", 15, Soft);

            Card(Score);
            var x = Score.x;
            var urgent = !match.Practice && match.TimeLeft <= 30;
            Center(x + 4, 24, 118, 41, Clock(match.Practice ? match.Elapsed : match.TimeLeft), 29, urgent ? Peach : Color.white);
            Center(x + 4, 62, 118, 22, match.Practice ? "연습 모드" : "남은 시간", 14, Soft);
            Fill(new Rect(x + 124, 35, 1, 44), Slate);
            var ratio = match.Grid.InfectionRatio;
            var target = match.Practice ? 1f : Mathf.Max(.001f, match.TargetRatio);
            Label(x + 144, 30, 94, 32, "저택 오염도", 17, Soft, true);
            Right(x + 240, 27, 136, 36, $"{ratio * 100:0.0}%", 25, Lilac);
            Right(x + 376, 31, 64, 32, $"/ {target * 100:0}%", 16, Soft);
            Meter(x + 145, 68, 295, 10, ratio / target, Lilac);
            if (!match.FoamOnScreen) DrawMap();
            if (match.Spectating)
            {
                DrawSpectator(actor);
                return;
            }
            DrawPlayer(actor);
            DrawControls(actor);
            if (match.Overview)
            {
                var r = new Rect(W / 2 - 157, 106, 314, 34);
                Fill(r, Panel, 17);
                Center(r.x, r.y, r.width, r.height, match.FlatView ? "전술 지도   ·   C 키로 2D 복귀" : "전술 지도   ·   C 키로 1인칭 복귀", 16, Mint);
            }
            else if (match.FirstPerson && !match.Captured && actor.Alive && !actor.Channeling)
            {
                var hint = new Rect(W / 2 - 134, 106, 268, 36);
                Fill(hint, Panel, 18);
                Center(hint.x, hint.y, hint.width, hint.height, match.Elapsed > 0 ? "클릭해서 계속하기" : "클릭해서 1인칭 플레이 시작", 16, Mint);
            }
            else if (!actor.Channeling && match.NoticeTime > 0 && !string.IsNullOrEmpty(match.Notice))
            {
                var width = Mathf.Clamp(match.Notice.Length * 16 + 34, 132, 490);
                var toast = new Rect((W - width) / 2, 106, width, 36);
                Fill(toast, Panel, 18);
                Center(toast.x + 8, toast.y, width - 16, 36, match.Notice, 16, Color.white);
            }
            if (!actor.Alive)
            {
                var r = new Rect(W / 2 - 158, H / 2 - 49, 316, 98);
                Card(r);
                Center(r.x, r.y + 12, 316, 36, "바이러스 제압", 24, Peach);
                Center(r.x, r.y + 49, 316, 34, $"{Mathf.CeilToInt(actor.RespawnRemaining)}초 후 복귀", 17, Color.white);
            }
            else if (actor.Channeling)
            {
                var duration = actor.IsVirus ? match.Settings.portalChannelSeconds : match.Settings.sealSeconds;
                var r = new Rect(W / 2 - 166, H - 179, 332, 62);
                Card(r);
                Label(r.x + 18, r.y + 7, 230, 30, actor.IsVirus ? "포탈 개방 중 · 취소 불가" : "포탈 영구 봉쇄 중", 17, Color.white, true);
                Right(r.x + 246, r.y + 7, 68, 30, $"{duration - actor.ChannelElapsed:0.0}초", 17, Gold);
                Meter(r.x + 18, r.y + 41, 296, 8, actor.ChannelElapsed / duration, actor.IsVirus ? Lilac : Mint);
            }
        }

        private void DrawSpectator(MvpActor actor)
        {
            var target = match.SpectatorTarget;
            var name = target == null ? "저택 전경" : LanGame ? LanName(target) : target.DisplayName;
            var alive = 0;
            foreach (var other in match.Actors) if (other.Alive && other.IsVirus == actor.IsVirus) alive++;
            var hint = target == null ? "관전할 생존자가 없습니다" :
                alive == 1 ? "생존자 관전" : "A / D    관전 대상 전환";
            var r = new Rect(W / 2 - 255, H - 96, 510, 76);
            Card(r);
            Label(r.x + 18, r.y + 8, 64, 30, "관전 중", 17, Mint, true);
            Label(r.x + 84, r.y + 8, 202, 30, name, 18, Color.white, true);
            Label(r.x + 18, r.y + 39, 268, 26, hint, 15, Soft);
            Fill(new Rect(r.x + 292, r.y + 14, 1, 48), Slate);
            Center(r.x + 294, r.y + 9, 216, 25, "스턴 중 · Tab 시점 전환", 15, Lilac);
            Center(r.x + 294, r.y + 34, 216, 32,
                $"{Mathf.CeilToInt(actor.RespawnRemaining)}초 후 복귀", 16, Gold);
        }

        private void DrawPlayer(MvpActor actor)
        {
            var roleIndex = Role(actor);
            var color = Accent(roleIndex);
            var panel = Player(actor.IsVirus);
            var x = panel.x + 16;
            var y = panel.y + 9;
            Card(panel);
            if ((match.FirstPerson || match.FlatView || match.FoamOnScreen) && actor.Alive)
            {
                if (actor.IsVirus) DrawHealth(actor, x + 24, panel.y - 9);
                var status = match.FoamOnScreen ? $"거품 {actor.BlindRemaining:0.0}초" :
                    actor.SlowRemaining > 0 ? $"감속 {actor.SlowRemaining:0.0}초" :
                    actor.BoostRemaining > 0 ? $"가속 {actor.BoostRemaining:0.0}초" : null;
                if (status != null)
                {
                    float left = x + (actor.CleanseBlocked ? 144 : 62);
                    Fill(new Rect(left, panel.y - 33, 100, 26), Panel, 13);
                    Center(left, panel.y - 33, 100, 26, status, 15, Gold);
                }
            }
            if (actor.Invulnerable)
            {
                Fill(new Rect(x + 60, panel.y - 37, 136, 31), Panel, 10);
                Center(x + 60, panel.y - 37, 136, 26, $"복귀 무적  {Mathf.CeilToInt(actor.InvulnerableRemaining)}초", 16, Ice);
                Meter(x + 70, panel.y - 12, 116, 3, actor.InvulnerableRemaining / MvpActor.RespawnProtectionSeconds, Ice);
            }
            if (actor.CleanseBlocked)
            {
                Fill(new Rect(x, panel.y - 37, 136, 31), Panel, 10);
                Center(x, panel.y - 37, 136, 26, $"정화 불가  {Mathf.CeilToInt(actor.CleanseBlockedRemaining)}초", 16, Peach);
                Meter(x + 10, panel.y - 12, 116, 3, actor.CleanseBlockedRemaining / match.Settings.cleanseBlockSeconds, Peach);
            }
            Label(x, y, 110, 30, Names[roleIndex], 22, color, true);
            Right(x + 110, y, 134, 30, $"에너지  {actor.Energy:0} / 100", 15, Soft);
            Meter(x, y + 34, 244, 9, actor.Energy / 100f, color);
            Fill(new Rect(x, y + 54, 26, 24), color, 7);
            Center(x, y + 54, 26, 24, "Q", 15, Ink);
            Label(x + 34, y + 51, 132, 29, Skills[roleIndex], 16, Color.white, true);
            var state = !actor.Alive || actor.Channeling ? "대기" :
                actor.SkillRemaining > 0 ? $"{actor.SkillRemaining:0.0}초" :
                actor.IsVirus && match.PortalCharges == 0 ? "소진" :
                actor.Energy < match.Settings.skillCost ? "보급 필요" :
                actor.IsVirus ? $"{match.PortalCharges}회 남음" : $"소모 {match.Settings.skillCost:0}";
            Right(x + 162, y + 51, 82, 29, state, 15, Soft);
            if (!actor.IsVirus) return;

            var bombColor = actor.Bombs > 0 ? Lilac : Soft;
            Fill(new Rect(x, y + 87, 26, 24), bombColor, 7);
            Center(x, y + 87, 26, 24, "R", 15, Ink);
            Label(x + 34, y + 84, 118, 29, $"오염 폭탄  {actor.Bombs}개", 16, bombColor, true);
            Right(x + 152, y + 84, 92, 29, $"포획 {actor.CapturedBugs} / {MvpMatch.BugsPerBomb}", 15, Soft);
            var step = (244f + 3) / MvpMatch.BugsPerBomb;
            for (var i = 0; i < MvpMatch.BugsPerBomb; i++)
                Fill(new Rect(x + i * step, y + 119, step - 3, 8), i < actor.CapturedBugs ? Lilac : Ink, 3);
        }

        private string ViewControls(MvpActor actor)
        {
            var action = match.Overview ? "경기 진행 중" :
                actor.IsVirus ? (actor.Bombs > 0 ? "우클릭 / R 오염 폭탄  ·  Q / F 포탈 생성" :
                    "우클릭 / Enter 슬라임 연출  ·  Q / F 포탈 생성") :
                actor.Role == 3 ? "Q 직격 제압  ·  E / 좌클릭 포탈 봉쇄" :
                $"Q {Skills[actor.Role]}  ·  E 포탈 {match.Settings.portalPauseSeconds:0}초 정지";
            return $"Tab {(match.FlatView ? "2D → 3D" : "3D → 2D")}  ·  {action}";
        }

        private void DrawControls(MvpActor actor)
        {
            var x = Controls.x + 16;
            var y = Controls.y + 10;
            Card(Controls);
            if (match.Overview)
            {
                Key(x, y, "C", match.FlatView ? "2D 복귀" : "1인칭 복귀");
                if (LanGame) Label(x + 152, y, 168, 28, "실시간 대전", 16, Mint, true);
                Label(x + 330, y, 366, 28, "지도에서는 이동과 스킬을 사용할 수 없어요.", 16, Soft);
            }
            else
            {
                var move = match.MoveInput;
                string keys = move.z > 0 ? (move.x < 0 ? "W+A" : move.x > 0 ? "W+D" : "W") :
                    move.z < 0 ? (move.x < 0 ? "S+A" : move.x > 0 ? "S+D" : "S") :
                    move.x < 0 ? "A" : move.x > 0 ? "D" : "WASD";
                Key(x, y, keys, "이동", 63, move != Vector3.zero);
                Key(x + 118, y, "Space", "점프", 64);
                if (actor.IsVirus)
                {
                    var action = match.TargetingBug ? "감염체 포획" : actor.AttackRemaining > 0 ?
                        $"차단 {actor.AttackRemaining:0.0}초" : match.TargetingFairy ? "정화 차단" : "진흙 배트";
                    Key(x + 238, y, "좌클릭", action, 58);
                    Key(x + 407, y, "E", "포탈 개방");
                }
                else
                {
                    Key(x + 238, y, "좌클릭", "제거", 58);
                    Key(x + 362, y, "우클릭 / Enter", actor.CleanseBlocked ? "정화 불가" : "분사 정화", 108);
                }
                Key(x + 565, y, "C", "전술 지도");
            }
            if (LanGame)
            {
                DrawLanControls(actor, x, y + 35);
                return;
            }
            Label(x, y + 35, 570, 26, ViewControls(actor), 15, Soft);
            Right(x + 574, y + 35, 122, 26, match.BotsEnabled ? "B  봇 작동 중" : "B  봇 정지", 15, match.BotsEnabled ? Mint : Gold);
        }

        private void Key(float x, float y, string key, string caption, float width = 30, bool active = false)
        {
            Fill(new Rect(x, y, width, 28), active ? Mint : Slate, 7);
            Center(x, y, width, 28, key, 15, active ? Ink : Color.white);
            Label(x + width + 8, y, 125, 28, caption, 16, Color.white);
        }

        private void DrawWorld(MvpActor actor)
        {
            if (match.FlatView) return;
            if (match.FoamOnScreen) return;
            var viewed = match.Spectating ? match.SpectatorTarget : actor;
            foreach (var p in match.Portals)
            {
                if (!p.Active && !p.Sealed && p.ReservedBy == null && !actor.IsVirus && viewed?.Role != 3) continue;
                if (!Project(p.Position, match.FirstPerson ? match.PortalTop : 2.7f, out var spot)) continue;
                var paused = p.PauseRemaining > 0 && p.ReservedBy == null && !p.Sealed;
                var color = p.ReservedBy != null ? Gold : p.Sealed ? Mint : paused ? Ice : p.Active ? Lilac : Gold;
                var status = p.ReservedBy != null ? (p.ReservedBy.IsVirus ? "개방 중" : "봉쇄 중") :
                    p.Sealed ? "봉쇄" : paused ? $"정지 {Mathf.CeilToInt(p.PauseRemaining)}초" : p.Active ? "활성" : "대기";
                var width = paused ? 80 : 58;
                Fill(new Rect(spot.x - width / 2, spot.y - 22, width, 22), Panel, 11);
                Center(spot.x - width / 2, spot.y - 22, width, 22, status, 14, color);
            }
            foreach (var other in match.Actors)
            {
                if (!other.Alive || (match.FirstPerson && other == viewed)) continue;
                if (!match.FirstPerson && !other.IsVirus && other != actor) continue;
                if (!other.Visual.gameObject.activeInHierarchy ||
                    !Project(other.transform.position, match.FirstPerson ? match.ActorTop(other) : 2.4f, out var spot)) continue;
                if (other.IsVirus)
                {
                    if (other.Invulnerable)
                    {
                        Fill(new Rect(spot.x - 41, spot.y - 22, 82, 21), Ice, 10);
                        Center(spot.x - 41, spot.y - 22, 82, 21, $"무적 {Mathf.CeilToInt(other.InvulnerableRemaining)}초", 14, Ink);
                        spot.y -= 24;
                    }
                    else
                    {
                        DrawHealth(other, spot.x, spot.y);
                        spot.y -= 11;
                    }
                }
                var self = other == actor;
                var name = self ? "나" : LanGame ? LanName(other) : other.DisplayName;
                var width = self ? 32 : LanGame ? Mathf.Clamp(16 + name.Length * 14, 52, 164) : other.IsVirus ? 72 : 48;
                var color = self ? Ink : Accent(Role(other));
                Fill(new Rect(spot.x - width / 2, spot.y - 22, width, 22), self ? Color.white : Panel, 11);
                Center(spot.x - width / 2, spot.y - 22, width, 22, name, 14, color);
            }
            if (match.FirstPerson && !match.Spectating && actor.Alive && !actor.Channeling) DrawReticle(actor, W / 2, H / 2);
        }

        private void DrawHealth(MvpActor actor, float x, float y)
        {
            var count = Mathf.Max(1, match.Settings.virusHitsToSuppress);
            var width = 48f / count;
            Fill(new Rect(x - 26, y - 9, 52, 9), Ink, 4);
            for (int i = 0; i < count; i++)
                Fill(new Rect(x - 24 + width * i, y - 7, width - 1, 5), actor.Invulnerable ? Ice : i < count - actor.Hits ? Peach : Slate, 2);
        }

        private bool Project(Vector3 world, float height, out Vector2 spot)
        {
            var camera = match.ViewCamera;
            var body = world + Vector3.up * (height * .65f);
            var p = camera.WorldToScreenPoint(world + Vector3.up * height);
            spot = new Vector2(p.x / Scale, (Screen.height - p.y) / Scale - 4);
            if (p.z <= camera.nearClipPlane || p.z >= camera.farClipPlane ||
                spot.x < 40 || spot.x > W - 40 || spot.y < 40 || spot.y > H || BlocksWorldInput(p, match.Selected.IsVirus, false)) return false;

            // Check the actual body rather than the raised nameplate, which could peek over a wall.
            if (match.FirstPerson)
            {
                var eye = camera.transform.position;
                if ((body - eye).sqrMagnitude > 18 * 18 ||
                    Vector3.Dot(camera.transform.forward, body - eye) <= camera.nearClipPlane ||
                    !match.Grid.LineClear(eye, world) ||
                    Physics.Linecast(eye, body, MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore)) return false;
                // Keep floating labels clear of the crosshair and interaction prompt.
                if (Mathf.Abs(spot.x - W / 2) < 95 && spot.y > H / 2 - 27 && spot.y < H / 2 + 88)
                    spot.y = H / 2 - 27;
            }
            return true;
        }

        private void DrawReticle(MvpActor actor, float x, float y)
        {
            var locked = match.TargetingBug || (actor.IsVirus && match.TargetingFairy);
            var empty = !actor.IsVirus && match.PumpNeedsRelease;
            var spraying = !actor.IsVirus && match.Spraying;
            var hint = empty ? "놓고 다시 누르기" : spraying ? null : ActionHint(actor);
            var color = locked ? Gold : empty || actor.CleanseBlocked ? Peach : spraying ? Mint :
                hint == null ? Color.white : actor.IsVirus ? Peach : Mint;
            Disc(x, y, 3.5f, Ink);
            Disc(x, y, 2, color);
            if (locked)
            {
                // Corner brackets keep the target visible even at the edge of aim assist.
                for (var i = -1; i <= 1; i += 2)
                for (var j = -1; j <= 1; j += 2)
                {
                    Tick(x + i * 11, y + j * 14, 9, 2, Gold);
                    Tick(x + i * 14, y + j * 11, 2, 9, Gold);
                }
            }
            else
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    Tick(x + side * 10, y, 6, 2, color);
                    Tick(x, y + side * 10, 2, 6, color);
                }
            }
            if (spraying || empty)
            {
                Fill(new Rect(x - 36, y + 23, 72, 10), Ink, 5);
                Meter(x - 34, y + 25, 68, 6, empty ? 0 : match.PumpFraction, Mint);
            }
            if (match.HitMarkerRemaining > 0)
            {
                DrawHitMarker(x, y);
                return;
            }
            if (hint == null) return;
            var width = Mathf.Clamp(hint.Length * 13 + 18, 82, 200);
            var top = y + (empty ? 39 : 25);
            Fill(new Rect(x - width / 2, top, width, 24), Panel, 12);
            Center(x - width / 2, top, width, 24, hint, 14, empty ? Peach : color);
        }

        private void DrawHitMarker(float x, float y)
        {
            float remaining = match.HitMarkerRemaining;
            float fade = Mathf.SmoothStep(0, 1, remaining / .2f);
            float impact = Mathf.SmoothStep(0, 1, (remaining - .51f) / .14f);
            bool suppressed = match.HitMarkerSuppressed;
            Color accent = suppressed ? Peach : Gold;
            accent.a = fade;
            Color shadow = Ink;
            shadow.a = fade;
            var before = GUI.matrix;
            try
            {
                GUI.matrix = before * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, 45), Vector3.one);
                float reach = 23 + 9 * impact;
                float length = (suppressed ? 18 : 13) + 4 * impact;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float offset = sign * reach - length / 2;
                    Fill(new Rect(offset - 2, -4, length + 4, 8), shadow, 4);
                    Fill(new Rect(-4, offset - 2, 8, length + 4), shadow, 4);
                    Fill(new Rect(offset, -2, length, 4), accent, 2);
                    Fill(new Rect(-2, offset, 4, length), accent, 2);
                }
            }
            finally { GUI.matrix = before; }

            float top = y + 43 + 6 * impact;
            Fill(new Rect(x - 70, top, 140, 32), shadow, 16);
            var confirmation = match.Selected.IsVirus ? (suppressed ? "폭탄 직격" : "정화 차단") :
                suppressed ? "바이러스 제압" : "바이러스 적중";
            Center(x - 70, top, 140, 32, confirmation, 17, accent);
        }

        private static void Tick(float x, float y, float width, float height, Color color)
        {
            var left = x - width / 2;
            var top = y - height / 2;
            Fill(new Rect(left - 1, top - 1, width + 2, height + 2), Ink, 2);
            Fill(new Rect(left, top, width, height), color, 1);
        }

        private string ActionHint(MvpActor actor)
        {
            if (match.TargetingBug) return actor.IsVirus ? "좌클릭 감염체 포획" : "좌클릭 제거";
            if (actor.IsVirus && match.TargetingFairy)
                return actor.AttackRemaining > 0 ? $"차단 대기 {actor.AttackRemaining:0.0}초" :
                    $"좌클릭 정화 차단 {match.Settings.cleanseBlockSeconds:0}초";
            var position = MvpActor.Flat(actor.transform.position);
            var settings = match.Settings;
            var closest = actor.Airborne ? null : match.ActionPortal(actor);
            if (closest != null && (closest.Position - position).sqrMagnitude <= settings.portalReach * settings.portalReach &&
                match.Grid.LineClear(position, closest.Position))
            {
                if (actor.IsVirus) return "E   포탈 개방";
                if (actor.Role == 3) return actor.Energy >= settings.skillCost ? "E   포탈 영구 봉쇄" : "봉쇄 에너지 부족";
                return actor.Energy >= settings.skillCost ?
                    $"E   {settings.portalPauseSeconds:0}초 정지 · 에너지 {settings.skillCost:0}" : "정지 에너지 부족";
            }
            if (actor.IsVirus || !match.AimingAtFloor) return null;
            var cell = MvpGrid.InfectionCell(match.Aim);
            if (cell < 0 || match.Grid.InfectionLevel[cell] == 0) return null;
            var target = MvpGrid.InfectionCenter(cell);
            if (Vector3.Distance(position, target) > settings.cleanRange || !match.Grid.LineClear(position, target)) return null;
            if (actor.CleanseBlocked) return $"정화 불가 {Mathf.CeilToInt(actor.CleanseBlockedRemaining)}초";
            return actor.Energy > 0 ? "우클릭 또는 Enter 유지" : "정화 에너지 부족";
        }

        // Cache the north/east edge of each cell. A wall is one pixel wide. Doorways
        // use the same links as bot navigation, even where both sides are walkable.
        private void BuildMap()
        {
            terrain = new Texture2D(MapWidth, MapHeight, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            System.Array.Fill(floor, -1);
            for (var i = 0; i < rooms.Length; i++)
            {
                var column = i % MvpGrid.Width;
                var row = i / MvpGrid.Width;
                rooms[i] = MvpManor.RoomIndex(column, MvpGrid.Depth - 1 - row);
                if (!match.Grid.Walkable[i]) continue;
                var east = false;
                var north = false;
                foreach (var neighbor in match.Grid.Neighbors(i))
                {
                    east |= neighbor == i + 1;
                    north |= neighbor == i + MvpGrid.Width;
                }
                // Four pixels per navigation cell allow a 2x2 group of infection cells.
                for (var y = 0; y < (north ? 4 : 3); y++)
                for (var x = 0; x < (east ? 4 : 3); x++)
                    floor[(row * 4 + y) * MapWidth + column * 4 + x] = i;
            }
        }

        private void DrawMap()
        {
            if (terrain == null) BuildMap();
            var viewed = match.Spectating ? match.SpectatorTarget : match.Selected;
            var position = (viewed ?? match.Selected).transform.position;
            if (lastMapTime > match.Elapsed || match.Elapsed - lastMapTime >= .15f)
            {
                var current = MvpGrid.Cell(position);
                var room = current >= 0 ? rooms[current] : -1;
                Color32 highlight = new Color32(57, 113, 121, 255);
                Color32 normal = Slate, wall = Ink, infected = MvpVisuals.Violet, severe = new Color32(247, 100, 220, 255);
                for (int i = 0; i < pixels.Length; i++)
                {
                    var cell = floor[i];
                    if (cell < 0) { pixels[i] = wall; continue; }
                    var level = match.Grid.InfectionLevel[(i / MapWidth / 2) * MvpGrid.InfectionWidth + i % MapWidth / 2];
                    pixels[i] = level >= 2 ? severe : level == 1 ? infected : rooms[cell] == room ? highlight : normal;
                }
                terrain.SetPixels32(pixels);
                terrain.Apply(false);
                lastMapTime = match.Elapsed;
            }
            Card(Map);
            var map = new Rect(Map.x + 12, Map.y + 44, 192, 128);
            Label(map.x, Map.y + 7, 76, 30, "버블 저택", 16, Soft, true);
            Right(map.x + 76, Map.y + 7, 116, 30, MvpManor.RoomName(position), 17, Color.white);
            GUI.DrawTexture(map, terrain);
            foreach (var p in match.Portals)
            {
                if (p.PauseRemaining > 0 && !p.Sealed)
                {
                    var point = MapPoint(map, p.Position);
                    Disc(point.x, point.y, 7, Ink);
                    Disc(point.x, point.y, 6, Ice);
                    Fill(new Rect(point.x - 3, point.y - 3, 2, 6), Ink);
                    Fill(new Rect(point.x + 1, point.y - 3, 2, 6), Ink);
                    continue;
                }
                Marker(map, p.Position, 6, p.Sealed ? Soft : p.Active ? Lilac : Gold);
                Marker(map, p.Position, 3, Ink);
            }
            foreach (var bug in match.Bugs) Marker(map, bug.Position, 1.8f, Gold);
            foreach (var a in match.Actors)
                if (a.Alive && a != viewed) Marker(map, a.transform.position, 3.3f, a.IsVirus ? Peach : Mint);
            if (match.Spectating) DrawRespawnPoint(MapPoint(map, match.Selected.transform.position));
            // Rotate every repaint, independently of the terrain's 150 ms refresh.
            if (viewed != null && viewed.Alive) DrawHeading(MapPoint(map, position), MinimapHeading(match), 32);
            var y = map.yMax + 18;
            var legend = new Vector2(map.x + 7, y);
            if (match.Spectating) DrawRespawnPoint(legend);
            else DrawHeading(legend, 0, 22);
            Label(map.x + 17, y - 12, 33, 24, match.Spectating ? (match.Selected.IsVirus ? "스턴" : "부활") : "나", 14, match.Spectating ? Gold : Color.white);
            Disc(map.x + 52, y, 4, Mint);
            Label(map.x + 62, y - 12, 44, 24, "요정", 14, Mint);
            Disc(map.x + 117, y, 4, Peach);
            Label(map.x + 127, y - 12, 65, 24, "바이러스", 14, Peach);
        }

        private static void DrawRespawnPoint(Vector2 point)
        {
            Disc(point.x, point.y, 7, Ink);
            Fill(new Rect(point.x - 5, point.y - 1.5f, 10, 3), Gold);
            Fill(new Rect(point.x - 1.5f, point.y - 5, 3, 10), Gold);
        }

        private Texture2D headingMarker;

        public static float MinimapHeading(MvpMatch game)
        {
            var viewed = game.Spectating ? game.SpectatorTarget : game.Selected;
            // Share the sprite's eight-way facing, including idle and spectators.
            // Gameplay aim can point elsewhere and must not rotate the 2D arrow.
            if (game.FlatView)
                return viewed == null ? 0f : game.GetComponent<MvpHud>().FlatAnimation(viewed).Direction * 45f;
            // The 3D map follows the camera, or the actor in tactical overview.
            var forward = game.FirstPerson ? game.ViewCamera.transform.forward : (viewed ?? game.Selected).transform.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private void DrawHeading(Vector2 center, float angle, float size)
        {
            if (headingMarker == null) headingMarker = BuildHeadingMarker();
            var before = GUI.matrix;
            try
            {
                GUI.matrix = before * Matrix4x4.TRS(center, Quaternion.Euler(0, 0, angle), Vector3.one);
                GUI.DrawTexture(new Rect(-size / 2, -size / 2, size, size), headingMarker);
            }
            finally { GUI.matrix = before; }
        }

        // Supersample one outlined arrow. The dark centre pin is the player's
        // exact position and stays fixed as the arrow turns over the map.
        private static Texture2D BuildHeadingMarker()
        {
            const int size = 128;
            var marker = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Minimap heading", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + .5f) * .25f - 16);
                float dy = (y + .5f) * .25f - 16;
                float side = (dy + dx * 1.95f - 10) * .46f;
                float notch = (-dy - dx * .5f - 3.5f) * .89f;
                float edge = Mathf.Max(Mathf.Max(side, notch), Mathf.Max(dx - 7, -dy - 6));
                if (edge <= 1.65f)
                    colors[y * size + x] = edge > 0 || dx * dx + dy * dy < 4 ? Ink : Color.white;
            }
            marker.SetPixels32(colors);
            marker.Apply(true, true);
            return marker;
        }

        private static Vector2 MapPoint(Rect map, Vector3 world)
        {
            var x = .5f + world.x / (MvpGrid.Width * MvpGrid.CellSize);
            var y = .5f - world.z / (MvpGrid.Depth * MvpGrid.CellSize);
            return new Vector2(map.x + x * map.width, map.y + y * map.height);
        }

        private static void Marker(Rect map, Vector3 world, float radius, Color color)
        {
            var point = MapPoint(map, world);
            Disc(point.x, point.y, radius, color);
        }

        // Leaving setup via ESC or Resume never applies the unfinished team or mode selection.
        private void ReadSetup()
        {
            practice = match.Practice;
            if (!match.Running || match.Selected == null) return;
            role = Role(match.Selected);
            fairies = viruses = portals = 0;
            charges = match.PortalCharges;
            foreach (var actor in match.Actors)
            {
                if (actor.IsVirus) viruses++;
                else fairies++;
            }
            foreach (var portal in match.Portals)
            {
                if (portal.Created) charges++;
                else portals++;
            }
        }

        private void DrawRoleChoices(float x, float y)
        {
            for (var i = 0; i < Names.Length; i++)
                if (Button(new Rect(x + i * 118, y, 108, 44), Names[i], role == i, Accent(i))) role = i;
        }

        private void DrawMenu()
        {
            Dim();
            var x = W / 2 - 290;
            var y = H / 2 - 330;
            Card(new Rect(x - 30, y - 26, 640, 712));
            Label(x, y, 440, 40, gameTitle, 26, Color.white, true);
            DrawViewChoice(x, y + 42);
            if (match.Lan != null)
            {
                if (Button(new Rect(x + 460, y, 120, 36), "LAN 홈", false)) { match.Lan.Leave(); return; }
            }
            else if (match.Running && !match.RoundOver) Right(x + 450, y, 130, 40, "일시 정지", 16, Mint);
            y += 84;
            if (Button(new Rect(x, y, 285, 42), "시간제 대전", !practice)) practice = false;
            if (Button(new Rect(x + 295, y, 285, 42), "무제한 연습", practice)) practice = true;
            Label(x, y + 48, 580, 28, practice ? "시간과 오염도에 관계없이 계속 플레이해요." :
                $"{Clock(match.RoundDuration)} 안에 오염도가 {match.TargetRatio * 100:0}%에 도달하면 바이러스가 승리해요.", 16, Soft);
            y += 85;
            fairies = Stepper(x, y, "요정", fairies, 4, 8);
            viruses = Stepper(x + 300, y, "바이러스", viruses, 1, 2);
            portals = Stepper(x, y + 56, "시작 포탈", portals, 1, match.PortalPoints.Length);
            charges = Stepper(x + 300, y + 56, "추가 생성 횟수", charges, 0, 10);
            y += 120;
            Label(x, y, 300, 30, match.Running && !match.RoundOver ? "이번 경기 역할 · 변경 불가" : "시작 역할", 18, Color.white, true);
            y += 38;
            if (match.Running && !match.RoundOver)
            {
                Label(x, y, 230, 44, match.Selected.DisplayName, 21, Accent(Role(match.Selected)), true);
            }
            else DrawRoleChoices(x, y);
            Label(x, y + 53, 580, 30, match.Running && !match.RoundOver ? "스턴 중에만 자동 관전하며, 회복하면 내 캐릭터로 복귀합니다." : role == 4 ? "E로 포탈 개방  ·  감염체 10마리 포획 시 폭탄 1개  ·  우클릭 / R 투척" :
                role == 3 ? "Q로 바이러스를 제압하고 E나 좌클릭으로 포탈을 영구 봉쇄해요." :
                $"Q  {Skills[role]}    ·    E로 {match.Settings.portalReach:0.#}m 안의 활성 포탈을 {match.Settings.portalPauseSeconds:0}초간 정지해요.", 16, Soft);
            y += 98;
            Fill(new Rect(x, y, 580, 1), Slate);
            Label(x, y + 12, 335, 42, "시작 포탈 중 한 곳이 열린 채로 시작해요.", 15, Soft);
            if (Button(new Rect(x + 370, y + 13, 210, 38), newLayout ? "포탈 위치 무작위" : $"현재 배치 유지  #{match.Seed}", false))
                newLayout = !newLayout;
            y += 66;
            DrawSensitivity(x, y);
            DrawVolumes(x, y + 50);
            y += 113;
            if (Button(new Rect(x, y, match.Running ? 376 : 580, 54), match.Running ? "새 경기 시작" : "경기 시작", true))
                StartGame();
            if (match.Running && Button(new Rect(x + 389, y, 191, 54), match.RoundOver ? "결과로 돌아가기" : "계속하기", false))
                match.ResumePlay();
        }

        private void DrawSliderTrack(Rect track, float fraction, Color accent, bool onPaper = false)
        {
            var width = track.width - SliderThumb.fixedWidth;
            var left = track.x + SliderThumb.fixedWidth / 2;
            Meter(left, track.y + 15, width, 8, fraction, accent);
            if (onPaper) Disc(left + width * fraction, track.y + 19, 11, Ink.linear);
            Disc(left + width * fraction, track.y + 19, 9, Color.white);
        }

        private void DrawVolumes(float x, float y, float width = 580, bool onPaper = false)
        {
            var sound = match.Sound;
            float half = (width - 32) / 2;
            var music = VolumeSlider(x, y, half, "배경음", sound.MusicVolume, Mint, onPaper);
            var effects = VolumeSlider(x + half + 32, y, half, "효과음", sound.EffectsVolume, Lilac, onPaper);
            if (!Mathf.Approximately(music, sound.MusicVolume)) sound.MusicVolume = music;
            if (!Mathf.Approximately(effects, sound.EffectsVolume)) sound.EffectsVolume = effects;
        }

        private float VolumeSlider(float x, float y, float width, string title, float current, Color accent, bool onPaper)
        {
            Label(x, y, 60, 38, title, 17, onPaper ? Ink : Color.white, true);
            var track = new Rect(x + 66, y, width - 124, 38);
            var value = GUI.HorizontalSlider(track, current, 0, 1, GUIStyle.none, SliderThumb);
            if (!Mathf.Approximately(value, current)) value = Mathf.Round(value * 100) / 100;
            DrawSliderTrack(track, value, accent, onPaper);
            Right(x + width - 54, y, 54, 38, $"{value * 100:0}%", 16, onPaper ? Slate : accent);
            return value;
        }

        private void DrawSensitivity(float x, float y)
        {
            const float min = .05f, max = 1f, initial = .325f;
            Label(x, y, 121, 38, "마우스 감도", 17, Color.white, true);
            var track = new Rect(x + 130, y, 262, 38);
            var current = match.MouseSensitivity;
            var value = GUI.HorizontalSlider(track, current, min, max, GUIStyle.none, SliderThumb);
            if (Button(new Rect(x + 474, y, 106, 38), "기본값", false)) value = initial;
            value = Mathf.Round(Mathf.Clamp(value, min, max) * 200f) / 200f;
            if (!Mathf.Approximately(current, value)) match.MouseSensitivity = value;
            DrawSliderTrack(track, Mathf.InverseLerp(min, max, match.MouseSensitivity), Mint);
            Center(x + 396, y, 72, 38, $"{match.MouseSensitivity:0.000}", 17, Mint);
        }

        private void DrawViewChoice(float x, float y, float width = 580)
        {
            Label(x, y, 114, 34, "내 시점 · Tab", 16, Soft, true);
            float half = (width - 124) / 2;
            if (Button(new Rect(x + 120, y, half - 4, 34), "2D", match.FlatView)) match.SetView2D(true);
            if (Button(new Rect(x + 124 + half, y, half - 4, 34), "3D 1인칭", !match.FlatView)) match.SetView2D(false);
        }

        private int Stepper(float x, float y, string label, int value, int min, int max)
        {
            Label(x, y, 135, 40, label, 17, Color.white, true);
            if (Button(new Rect(x + 141, y, 40, 40), "−", false)) value--;
            Center(x + 181, y, 59, 40, value.ToString(), 19, Color.white);
            if (Button(new Rect(x + 240, y, 40, 40), "+", false)) value++;
            return Mathf.Clamp(value, min, max);
        }

        private void DrawResult()
        {
            Dim();
            var x = W / 2 - 252;
            var y = H / 2 - 142;
            Card(new Rect(x - 26, y - 25, 556, 334));
            DrawResultStats(x, y);
            if (Button(new Rect(x, y + 222, 246, 52), "다시 플레이", true))
            {
                ReadSetup();
                StartGame();
            }
            if (Button(new Rect(x + 258, y + 222, 246, 52), "경기 설정", false)) match.MenuOpen = true;
        }

        private void DrawResultStats(float x, float y)
        {
            var winner = match.VirusWon ? Peach : Mint;
            Center(x, y, 504, 26, $"버블 저택    /    {Clock(match.Elapsed)}", 16, Soft);
            Center(x, y + 30, 504, 62, match.VirusWon ? "바이러스 승리" : "요정 승리", 37, winner);
            Center(x, y + 94, 504, 34, $"최종 오염도   {match.Grid.InfectionRatio * 100:0.0}%   /   {match.TargetRatio * 100:0}%", 19, Color.white);
            Meter(x + 58, y + 140, 388, 10, match.Grid.InfectionRatio / match.TargetRatio, Lilac);
            Center(x, y + 166, 504, 30, $"감염체 제거   {match.RemovedBugs}마리          정화   {match.CleanedCells}칸", 16, Soft);
        }

        private void StartGame()
        {
            if (newLayout) match.Seed = Random.Range(1, 100000);
            match.Practice = practice;
            lastMapTime = -1;
            match.BeginRound(fairies, viruses, portals, charges, role);
        }

        private bool Button(Rect rect, string caption, bool selected, Color? accent = null, bool submit = false)
        {
            var over = rect.Contains(Event.current.mousePosition);
            var color = selected ? accent ?? Mint : Slate;
            Fill(rect, over ? Color.Lerp(color, Color.white, .16f) : color, 12);
            Center(rect.x, rect.y, rect.width, rect.height, caption, 17, selected ? Ink : Color.white);
            return Clicked(rect, submit);
        }

        private bool Clicked(Rect rect, bool submit = false)
        {
            if (!GUI.Button(rect, GUIContent.none, GUIStyle.none) && !submit) return false;
            match.Sound.Click();
            return true;
        }

        private static void Bottle(float x, float y, Color color)
        {
            Fill(new Rect(x - 15, y - 11, 30, 32), color, 10);
            Fill(new Rect(x - 6, y - 18, 12, 8), color, 3);
            Fill(new Rect(x - 7, y - 22, 22, 5), Color.white, 3);
            Disc(x - 6, y + 3, 2.4f, Ink);
            Disc(x + 6, y + 3, 2.4f, Ink);
            Fill(new Rect(x - 3, y + 9, 6, 3), Ink, 1.5f);
            Disc(x + 20, y - 7, 4, Lilac);
            Disc(x + 24, y - 16, 2, Color.white);
        }

        private void Center(float x, float y, float w, float h, string value, int size, Color color) =>
            Label(x, y, w, h, value, size, color, true, TextAnchor.MiddleCenter);

        private void Right(float x, float y, float w, float h, string value, int size, Color color) =>
            Label(x, y, w, h, value, size, color, true, TextAnchor.MiddleRight);

        private void Label(float x, float y, float w, float h, string value, int size, Color color,
            bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            text.alignment = anchor;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, h), value, text);
        }

        private static void Card(Rect r)
        {
            Fill(new Rect(r.x, r.y + 4, r.width, r.height), new Color(0, 0, .1f, .22f), 18);
            Fill(r, Panel, 18);
        }

        private static void Dim() => Fill(new Rect(0, 0, W, H), new Color(.03f, .04f, .13f, .63f));

        private static void Meter(float x, float y, float w, float h, float fraction, Color color)
        {
            Fill(new Rect(x, y, w, h), Slate, h / 2);
            var width = w * Mathf.Clamp01(fraction);
            if (width > 0) Fill(new Rect(x, y, width, h), color, Mathf.Min(h, width) / 2);
        }

        private static void Disc(float x, float y, float radius, Color color) =>
            Fill(new Rect(x - radius, y - radius, radius * 2, radius * 2), color, radius);

        private static void Fill(Rect r, Color color, float radius = 0)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
