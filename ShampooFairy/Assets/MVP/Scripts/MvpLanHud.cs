using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpHud
    {
        private ManorLan Lan => match.Lan;
        private bool LanGame => Lan != null && Lan.Stage == LanStage.Game;
        private readonly string guestName = $"요정{(System.Guid.NewGuid().GetHashCode() & int.MaxValue) % 10000:0000}";
        private string nickname = "", roomTitle = "", address = "";
        private string PlayerName => string.IsNullOrWhiteSpace(nickname) ? guestName : nickname.Trim();
        private GUIStyle inputStyle;
        private int roomPage;
        private bool choosingSoloRole;
        private float copiedUntil, addressHintUntil;
        private LanStage? lastStage;
        private Texture2D[] homeCast;
        private Texture2D roomTissue, fairyLogo;
        private static readonly Color TealInk = new Color32(12, 107, 106, 255);

        // Do not let a previous solo round's setup or results cover the network screens.
        private bool DrawLan()
        {
            if (lastStage != Lan.Stage)
            {
                GUI.FocusControl(null);
                lastStage = Lan.Stage;
                editing = false;
                copiedUntil = addressHintUntil = 0;
                lastMapTime = -1;
            }
            switch (Lan.Stage)
            {
                case LanStage.Home: DrawHome(); break;
                case LanStage.Connecting: DrawConnecting(); break;
                case LanStage.Lobby: DrawLobby(); break;
                case LanStage.Game:
                    if (match.MenuOpen || match.RoundOver) DrawLanMenu();
                    else if (match.Selected != null && match.Grid != null) DrawPlay(match.Selected);
                    else DrawConnecting();
                    break;
                default: return false;
            }
            return true;
        }

        private string Field(Rect rect, string id, string value, string placeholder, int length)
        {
            if (inputStyle == null)
            {
                inputStyle = new GUIStyle
                {
                    font = font, fontSize = 18, clipping = TextClipping.Clip,
                    alignment = TextAnchor.MiddleLeft, padding = new RectOffset(13, 13, 0, 0)
                };
                inputStyle.normal.textColor = inputStyle.focused.textColor = Ink;
            }
            var focus = GUI.GetNameOfFocusedControl() == id;
            Fill(rect, focus ? TealInk.linear : Slate.linear, 12);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4),
                focus ? Color.white : new Color32(221, 226, 250, 255), 10);
            GUI.SetNextControlName(id);
            var result = GUI.TextField(rect, value, length, inputStyle);
            if (result.Length == 0 && !focus)
                Label(rect.x + 13, rect.y, rect.width - 26, rect.height, placeholder, 17, new Color32(103, 106, 135, 255));
            return result.Replace("\n", "").Replace("\r", "");
        }

        private void DrawSoloSetup()
        {
            var x = W / 2 - 290;
            var y = H / 2 - 110;
            Card(new Rect(x - 30, y - 26, 640, 272));
            Label(x, y, 580, 40, "혼자 플레이  /  시작 역할", 26, Color.white, true);
            Label(x, y + 44, 580, 28, "경기가 끝날 때까지 선택한 역할로 플레이합니다.", 16, Soft);
            DrawRoleChoices(x, y + 88);
            if (Button(new Rect(x, y + 166, 185, 54), "돌아가기", false)) choosingSoloRole = false;
            if (Button(new Rect(x + 199, y + 166, 381, 54), "경기 시작", true))
            {
                choosingSoloRole = false;
                Lan.Solo(role);
            }
        }

        private void DrawHome()
        {
            Dim();
            if (choosingSoloRole)
            {
                DrawSoloSetup();
                return;
            }
            var x = W / 2 - 480;
            var y = H / 2 - 152;
            DrawHomePaper(x, y);
            DrawHomeCast(x - 24, y);
            Label(x + 405, y + 32, 67, 48, "닉네임", 18, Ink, true);
            nickname = Field(new Rect(x + 472, y + 32, 265, 48), "nickname", nickname, guestName, 12);
            if (PaperButton(new Rect(x + 765, y + 32, 189, 48), "혼자 플레이", Gold))
            {
                GUI.FocusControl(null);
                role = 0;
                choosingSoloRole = true;
                return;
            }

            var left = x + 6;
            const float formWidth = 365;
            Fill(new Rect(left - 3, y + 135, 116, 10), Mint, 5);
            Label(left, y + 111, formWidth, 38, "새 방 열기", 24, Ink, true);
            Label(left, y + 180, formWidth, 27, "방 이름", 17, Slate, true);
            roomTitle = Field(new Rect(left, y + 211, formWidth, 48), "room", roomTitle, "버블 저택", 20);
            Label(left, y + 266, formWidth, 26, "빈자리는 봇이 채워요.", 16, Slate);
            if (PaperButton(new Rect(left, y + 324, formWidth, 48), "방 만들기", Mint))
            {
                Lan.Host(PlayerName, string.IsNullOrWhiteSpace(roomTitle) ? "버블 저택" : roomTitle.Trim());
                return;
            }

            var right = x + 458;
            // Allocate all text field IDs before the changing list of discovered rooms.
            Label(right, y + 294, 496, 27, "방장 IP로 직접 참가", 17, Slate, true);
            var enter = Event.current.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "address" &&
                        (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            address = Field(new Rect(right, y + 324, 334, 48), "address", address, "IPv4 주소 입력", 15);
            if (PaperButton(new Rect(right + 352, y + 324, 144, 48), "참가하기", Lilac, enter))
            {
                if (enter && Event.current.type != EventType.Used) Event.current.Use();
                if (string.IsNullOrWhiteSpace(address))
                {
                    GUI.FocusControl("address");
                    addressHintUntil = Time.unscaledTime + 2;
                }
                else Lan.Join(PlayerName, address.Trim());
                return;
            }
            // Keep the active slider's control ID stable while LAN rooms appear and disappear.
            DrawVolumes(left, y + 396, 948, onPaper: true);
            DrawRooms(right, y + 111);
            if (Time.unscaledTime < addressHintUntil && address.Length == 0)
                Center(x, y + 427, 960, 42, "방장에게 받은 IPv4 주소를 입력하세요.", 16, TealInk);
            else Status(x, y + 427, 960, "최대 10명    ·    방을 만들거나 목록에서 참가할 방을 선택하세요.", onPaper: true);
            Center(x, y + 462, 960, 20, "Waterfall Loop & Water Splash  ·  vinish.dev/free-vfx  ·  CC BY 4.0  ·  게임용 변형", 12, Slate);
        }

        private bool PaperButton(Rect rect, string label, Color accent, bool submit = false)
        {
            Fill(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 6), Ink.linear, 14);
            return Button(rect, label, true, accent, submit);
        }

        private void DrawHomePaper(float x, float y)
        {
            if (Event.current.type != EventType.Repaint) return;
            roomTissue ??= Resources.Load<Texture2D>("RoomTissue");
            fairyLogo ??= Resources.Load<Texture2D>("FairyLogo");
            var paper = new Rect(x - 110, y - 66, 1180, 618);
            Fill(new Rect(x - 60, y + 12, 1080, 490), Color.white, 42);
            if (roomTissue != null)
            {
                // Extend only the center so the bubbles and folded corner keep their proportions.
                const float edge = .21f;
                float side = paper.height * roomTissue.width / roomTissue.height * edge;
                GUI.DrawTextureWithTexCoords(new Rect(paper.x, paper.y, side, paper.height),
                    roomTissue, new Rect(0, 0, edge, 1));
                GUI.DrawTextureWithTexCoords(new Rect(paper.x + side, paper.y, paper.width - 2 * side, paper.height),
                    roomTissue, new Rect(edge, 0, 1 - 2 * edge, 1));
                GUI.DrawTextureWithTexCoords(new Rect(paper.xMax - side, paper.y, side, paper.height),
                    roomTissue, new Rect(1 - edge, 0, edge, 1));
            }
            var title = new Rect(x + 23, y + 1, 330, 105);
            if (fairyLogo != null) GUI.DrawTexture(title, fairyLogo, ScaleMode.ScaleToFit);
            else Center(title.x, title.y, title.width, title.height, gameTitle, 39, Ink);
            for (int i = 0; i < 21; i++) Disc(x + 414, y + 120 + 12 * i, 2, Soft.linear);
            Fill(new Rect(x + 6, y + 390, 948, 2), Soft.linear, 1);
        }

        private void DrawHomeCast(float x, float y)
        {
            if (Event.current.type != EventType.Repaint) return;
            // Same order as Names and the lobby role IDs.
            homeCast ??= new[]
            {
                Resources.Load<Texture2D>("HomeCast/Shampoo"),
                Resources.Load<Texture2D>("HomeCast/Rinse"),
                Resources.Load<Texture2D>("HomeCast/Soap"),
                Resources.Load<Texture2D>("HomeCast/Bleach"),
                Resources.Load<Texture2D>("HomeCast/Virus")
            };
            for (var i = 0; i < homeCast.Length; i++)
            {
                var cx = x + 104 + i * 200;
                var rise = 4 * Mathf.Sin(Time.unscaledTime * 1.8f + i * 1.4f);
                if (homeCast[i] != null)
                    GUI.DrawTexture(new Rect(cx - 99, y - 224 + rise, 198, 198), homeCast[i], ScaleMode.ScaleToFit);
                var tint = i == 4 ? Lilac : Accent(i);
                Fill(new Rect(cx - 53, y - 37, 106, 34), new Color32(9, 10, 28, 250), 17);
                Center(cx - 53, y - 37, 106, 34, Names[i], 18, tint);
            }
        }

        private void DrawRooms(float x, float y)
        {
            const int perPage = 3;
            var count = Lan.Rooms.Count;
            var pages = Mathf.Max(1, (count + perPage - 1) / perPage);
            roomPage = Mathf.Clamp(roomPage, 0, pages - 1);
            Fill(new Rect(x - 3, y + 24, 215, 10), Lilac, 5);
            Label(x, y, 278, 38, "같은 네트워크의 방", 24, Ink, true);
            if (pages > 1)
            {
                if (Button(new Rect(x + 354, y, 36, 35), "<", false)) roomPage = (roomPage + pages - 1) % pages;
                Center(x + 390, y, 70, 35, $"{roomPage + 1} / {pages}", 15, Slate);
                if (Button(new Rect(x + 460, y, 36, 35), ">", false)) roomPage = (roomPage + 1) % pages;
            }
            else
            {
                Disc(x + 398, y + 19, 4 + Mathf.Sin(Time.unscaledTime * 3), TealInk.linear);
                Right(x + 411, y, 85, 38, count > 0 ? $"{count}개 발견" : "검색 중", 16, TealInk);
            }
            if (count == 0)
            {
                Center(x, y + 74, 496, 34, "아직 열린 방이 없어요", 19, Ink);
                Center(x, y + 111, 496, 29, "목록은 자동으로 갱신돼요. IP로 직접 참가해도 돼요.", 15, Slate);
            }
            for (int i = 0; i < perPage && roomPage * perPage + i < count; i++)
            {
                var room = Lan.Rooms[roomPage * perPage + i];
                var row = new Rect(x, y + 40 + i * 48, 496, 44);
                bool join = !room.Playing && room.Humans < 10;
                bool over = join && row.Contains(Event.current.mousePosition);
                Fill(row, over ? Slate : Panel, 11);
                Disc(x + 17, row.center.y, 4, join ? Mint : Soft);
                var title = string.IsNullOrWhiteSpace(room.Name) ? "버블 저택" : room.Name;
                Label(x + 32, row.y + 1, 288, 23, title, title.Length > 16 ? 14 : 17, Color.white, true);
                Label(x + 32, row.y + 23, 292, 19, room.Ip, 14, Soft);
                Center(x + 320, row.y, 74, row.height, $"{room.Humans} / 10", 15, Soft);
                Center(x + 397, row.y, 94, row.height, room.Playing ? "경기 중" : join ? "참가" : "정원 마감",
                    16, join ? Mint : Soft);
                if (join && Clicked(row))
                {
                    Lan.Join(PlayerName, room.Ip);
                    return;
                }
            }
        }

        private void DrawConnecting()
        {
            Dim();
            var x = W / 2 - 240;
            var y = H / 2 - 135;
            Card(new Rect(x, y, 480, 270));
            Bottle(x + 240, y + 50, Mint);
            Center(x, y + 87, 480, 38, "대기실에 연결 중", 25, Color.white);
            Status(x + 20, y + 126, 440, Lan.Address);
            if (Button(new Rect(x + 145, y + 191, 190, 48), "연결 취소", false)) Lan.Leave();
        }

        private void Status(float x, float y, float width, string fallback, bool onPaper = false)
        {
            var info = !string.IsNullOrWhiteSpace(Lan.Status);
            var color = onPaper ? (info ? TealInk : Slate) : (info ? Gold : Soft);
            Center(x, y, width, 42, info ? Lan.Status : fallback, 16, color);
        }

        private void DrawLobby()
        {
            Dim();
            var x = W / 2 - 502;
            var y = H / 2 - 316;
            Card(new Rect(x, y, 1004, 632));
            Bottle(x + 58, y + 51, Mint);
            Label(x + 95, y + 14, 456, 28, "LAN 대기실", 16, Mint, true);
            var title = string.IsNullOrWhiteSpace(Lan.RoomName) ? "버블 저택" : Lan.RoomName;
            Label(x + 94, y + 42, 472, 40, title, title.Length > 18 ? 22 : 25, Color.white, true);
            Right(x + 578, y + 32, 247, 40, $"방장 IP   {Lan.Address}", 17, Soft);
            if (Button(new Rect(x + 840, y + 30, 136, 44),
                       Time.unscaledTime < copiedUntil ? "복사 완료" : "주소 복사", false))
            {
                GUIUtility.systemCopyBuffer = Lan.Address;
                copiedUntil = Time.unscaledTime + 1.5f;
            }
            DrawSeats(x + 28, y + 100);

            var right = x + 532;
            var preferred = -1;
            var actual = -1;
            foreach (var seat in Lan.Players)
                if (seat.Id == Lan.Me && seat.Id >= 0) { preferred = seat.Preference; actual = seat.Role; break; }
            Label(right, y + 107, 210, 36, "내 희망 역할", 21, Color.white, true);
            if (actual >= 0)
                Right(right + 210, y + 107, 230, 36, $"현재 배정    {Names[actual]}", 17, Accent(actual));
            for (var i = 0; i < 6; i++)
            {
                int index = i - 1;
                if (Button(new Rect(right + (i % 3) * 150, y + 157 + i / 3 * 54, 140, 44),
                           index < 0 ? "자동 배정" : Names[index], preferred == index, index < 0 ? Mint : Accent(index)))
                    Lan.Prefer(index);
            }
            Label(right, y + 266, 442, 28, "희망 역할이 차면 다른 자리에 자동으로 배정돼요.", 15, Soft);
            Fill(new Rect(right, y + 307, 440, 1), Slate);
            Label(right, y + 322, 200, 35, "포탈 설정", 20, Color.white, true);
            Right(right + 200, y + 322, 240, 35, Lan.IsHost ? "방장 권한" : "방장만 변경 가능", 15, Soft);
            if (Lan.IsHost)
            {
                int start = Stepper(right, y + 370, "시작 포탈", Lan.Portals, 1, match.PortalPoints.Length);
                int extra = Stepper(right, y + 422, "추가 생성 횟수", Lan.Charges, 0, 10);
                if (start != Lan.Portals || extra != Lan.Charges) Lan.Configure(start, extra);
            }
            else
            {
                Label(right, y + 370, 260, 40, "시작 포탈", 17, Soft);
                Right(right + 260, y + 370, 180, 40, $"{Lan.Portals}개", 18, Color.white);
                Label(right, y + 422, 260, 40, "추가 생성 횟수", 17, Soft);
                Right(right + 260, y + 422, 180, 40, $"{Lan.Charges}회", 18, Color.white);
            }
            Label(right, y + 472, 440, 28,
                $"{Clock(match.RoundDuration)} 안에 오염도 {match.TargetRatio * 100:0}%에 도달하면 바이러스 승리", 16, Soft);
            Status(right, y + 505, 440, Lan.IsHost ? "시작하면 빈자리에 봇이 들어와요." : "방장이 경기를 시작하면 자동으로 입장해요.");
            if (Button(new Rect(right, y + 554, 179, 50), Lan.IsHost ? "방 닫고 나가기" : "방 나가기", false))
            { Lan.Leave(); return; }
            if (Lan.IsHost)
            {
                if (Button(new Rect(right + 190, y + 554, 250, 50), "경기 시작", true)) Lan.StartGame();
            }
            else Center(right + 190, y + 554, 250, 50, "시작 대기 중", 17, Mint);
        }

        private void DrawSeats(float x, float y)
        {
            Fill(new Rect(x, y, 478, 504), Ink, 16);
            var players = Lan.Players;
            Label(x + 18, y + 10, 240, 40, $"참가자  {Lan.Humans} / 10", 21, Color.white, true);
            Right(x + 256, y + 10, 202, 40, $"봇  {players.Count - Lan.Humans}명", 16, Soft);
            Label(x + 22, y + 57, 228, 24, "닉네임", 15, Soft);
            Center(x + 254, y + 57, 94, 24, "희망", 15, Soft);
            Center(x + 350, y + 57, 108, 24, "배정", 15, Soft);
            for (int i = 0; i < players.Count && i < 10; i++)
            {
                var seat = players[i];
                var row = y + 89 + 40 * i;
                bool bot = seat.Id < 0;
                bool me = !bot && seat.Id == Lan.Me;
                if (me) Fill(new Rect(x + 10, row, 458, 38), Slate, 10);
                Disc(x + 22, row + 19, 4, bot ? Soft : Mint);
                var name = bot ? $"봇 {i + 1:00}" : seat.Name;
                if (string.IsNullOrWhiteSpace(name)) name = Names[seat.Role];
                Label(x + 35, row, 150, 38, name, name.Length > 9 ? 13 : 16, bot ? Soft : Color.white, !bot);
                var badge = seat.Id == 0 ? (me ? "나 · 방장" : "방장") : me ? "나" : "";
                Center(x + 182, row, 68, 38, badge, 14, me ? Mint : Soft);
                Center(x + 254, row, 94, 38, bot ? "—" : seat.Preference < 0 ? "자동" : Names[seat.Preference], 15, Soft);
                Center(x + 350, row, 108, 38, Names[seat.Role], 16, Accent(seat.Role));
            }
            if (players.Count < 10)
                Center(x + 15, y + 84 + players.Count * 40, 448, 42, "친구가 들어오면 팀 구성이 갱신돼요.", 15, Soft);
        }

        private void DrawLanMenu()
        {
            Dim();
            var result = match.RoundOver;
            var x = W / 2 - 290;
            var height = result ? 524 : 418;
            var y = (H - height) / 2;
            Card(new Rect(x - 30, y, 640, height));
            if (result) DrawResultStats(x + 38, y + 17);
            else
            {
                Label(x, y + 22, 405, 40, "개인 설정", 26, Color.white, true);
                Right(x + 405, y + 22, 175, 40, $"LAN   {Lan.Humans} / 10", 17, Mint);
                Label(x, y + 74, 580, 28, "설정을 보는 동안에도 경기는 계속됩니다.", 17, Gold);
            }
            var bottom = y + height;
            DrawViewChoice(x, bottom - 290);
            DrawSensitivity(x, bottom - 240);
            DrawVolumes(x, bottom - 190);
            Status(x, bottom - 139, 580, result && !Lan.IsHost ? "방장이 대기실로 돌아가기를 기다리는 중입니다." : Lan.RoomName);
            if (Button(new Rect(x, bottom - 82, result && !Lan.IsHost ? 580 : 170, 52),
                       Lan.IsHost ? "방 닫고 나가기" : "방 나가기", false))
            { Lan.Leave(); return; }
            if (Lan.IsHost && Button(new Rect(x + 182, bottom - 82, result ? 398 : 210, 52), "모두 대기실로", result))
            { Lan.ReturnToLobby(); return; }
            if (!result && Button(new Rect(x + (Lan.IsHost ? 404 : 182), bottom - 82, Lan.IsHost ? 176 : 398, 52), "계속하기", true))
                match.ResumePlay();
        }

        private string LanName(MvpActor actor)
        {
            int index = match.Actors.IndexOf(actor);
            if (index < 0 || index >= Lan.Players.Count) return actor.DisplayName;
            var seat = Lan.Players[index];
            var name = seat.Id < 0 ? "봇" : seat.Name;
            if (string.IsNullOrWhiteSpace(name)) return actor.DisplayName;
            if (name.Length > 7) name = name.Substring(0, char.IsHighSurrogate(name[5]) ? 5 : 6) + "…";
            return $"{name} · {actor.DisplayName}";
        }

        private void DrawLanControls(MvpActor actor, float x, float y)
        {
            var instructions = ViewControls(actor);
            Label(x, y, 415, 26, instructions, 15, Soft);
            var index = match.Actors.IndexOf(actor);
            var me = index < 0 || index >= Lan.Players.Count ? PlayerName : Lan.Players[index].Name;
            Right(x + 416, y, 280, 26, $"{me}    ·    LAN {Lan.Humans}명 연결", 15, Mint);
        }
    }
}
