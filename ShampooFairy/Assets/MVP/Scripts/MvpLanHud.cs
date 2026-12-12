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
                inputStyle.normal.textColor = inputStyle.focused.textColor = Color.white;
            }
            var focus = GUI.GetNameOfFocusedControl() == id;
            Fill(rect, focus ? Mint : Slate, 12);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), Ink, 10);
            GUI.SetNextControlName(id);
            var result = GUI.TextField(rect, value, length, inputStyle);
            if (result.Length == 0 && !focus)
                Label(rect.x + 13, rect.y, rect.width - 26, rect.height, placeholder, 17, Soft);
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
            var y = H / 2 - 314;
            Card(new Rect(x, y, 960, 628));
            Bottle(x + 62, y + 57, Mint);
            Label(x + 102, y + 19, 224, 47, "샴푸요정", 34, Color.white, true);
            Label(x + 103, y + 64, 236, 27, "버블 저택    /    LAN 대전", 16, Mint, true);
            Label(x + 356, y + 34, 74, 48, "닉네임", 17, Soft, true);
            nickname = Field(new Rect(x + 426, y + 34, 284, 48), "nickname", nickname, guestName, 12);
            if (Button(new Rect(x + 734, y + 34, 198, 48), "혼자 플레이", false))
            {
                GUI.FocusControl(null);
                role = 0;
                choosingSoloRole = true;
                return;
            }

            Fill(new Rect(x + 28, y + 112, 344, 390), new Color32(32, 57, 71, 255), 17);
            var left = x + 52;
            Label(left, y + 128, 296, 38, "새 방 열기", 23, Color.white, true);
            Label(left, y + 169, 296, 24, "같은 네트워크의 친구를 초대하세요.", 16, Soft);
            DrawParty(left + 148, y + 247);
            Label(left, y + 292, 296, 28, "방 이름", 16, Soft, true);
            roomTitle = Field(new Rect(left, y + 326, 296, 48), "room", roomTitle, "버블 저택", 20);
            Label(left, y + 382, 296, 26, "빈자리는 봇이 채워요.", 15, Soft);
            if (Button(new Rect(left, y + 424, 296, 54), "방 만들기", true))
            {
                Lan.Host(PlayerName, string.IsNullOrWhiteSpace(roomTitle) ? "버블 저택" : roomTitle.Trim());
                return;
            }

            Fill(new Rect(x + 388, y + 112, 544, 390), new Color32(39, 39, 72, 255), 17);
            var right = x + 412;
            // Allocate all text field IDs before the changing list of discovered rooms.
            Fill(new Rect(right, y + 366, 496, 1), Slate);
            Label(right, y + 380, 496, 28, "방장 IP로 직접 참가", 16, Soft, true);
            var enter = Event.current.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "address" &&
                        (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            address = Field(new Rect(right, y + 421, 340, 54), "address", address, "IPv4 주소 입력", 15);
            if (Button(new Rect(right + 352, y + 421, 144, 54), "참가하기", true, Lilac, submit: enter))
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
            DrawVolumes(x + 52, y + 515, 856);
            DrawRooms(right, y + 128);
            if (Time.unscaledTime < addressHintUntil && address.Length == 0)
                Center(x + 30, y + 556, 900, 42, "방장에게 받은 IPv4 주소를 입력하세요.", 16, Gold);
            else Status(x + 30, y + 556, 900, "최대 10명    ·    방을 만들거나 목록에서 참가할 방을 선택하세요.");
            Center(x, y + 598, 960, 22, "Waterfall Loop & Water Splash  ·  vinish.dev/free-vfx  ·  CC BY 4.0  ·  게임용 변형", 12, Soft);
        }

        private static void DrawParty(float x, float y)
        {
            for (var i = 0; i < 4; i++)
            {
                var rise = Mathf.Sin(Time.unscaledTime * 1.8f + i * 1.4f);
                var px = x - 120 + i * 52;
                Fill(new Rect(px - 14, y + 24, 28, 6), Ink, 3);
                Bottle(px, y - 5 + rise * 4, Accent(i));
                Disc(px - 22, y - 21 + rise * 6, 3, Accent(i));
            }
            var virus = new Vector2(x + 111, y - 4 + 5 * Mathf.Cos(Time.unscaledTime * 2));
            for (int i = 0; i < 8; i++)
            {
                var angle = i * Mathf.PI / 4 + Time.unscaledTime * .4f;
                Disc(virus.x + Mathf.Cos(angle) * 20, virus.y + Mathf.Sin(angle) * 20, 6, Peach);
            }
            Disc(virus.x, virus.y, 20, Peach);
            Disc(virus.x - 7, virus.y - 2, 4, Ink);
            Disc(virus.x + 7, virus.y - 2, 4, Ink);
            Disc(virus.x, virus.y + 7, 3, Ink);
        }

        private void DrawRooms(float x, float y)
        {
            const int perPage = 3;
            var count = Lan.Rooms.Count;
            var pages = Mathf.Max(1, (count + perPage - 1) / perPage);
            roomPage = Mathf.Clamp(roomPage, 0, pages - 1);
            Label(x, y, 278, 38, "같은 네트워크의 방", 23, Color.white, true);
            if (pages > 1)
            {
                if (Button(new Rect(x + 354, y, 36, 35), "<", false)) roomPage = (roomPage + pages - 1) % pages;
                Center(x + 390, y, 70, 35, $"{roomPage + 1} / {pages}", 15, Soft);
                if (Button(new Rect(x + 460, y, 36, 35), ">", false)) roomPage = (roomPage + 1) % pages;
            }
            else
            {
                Disc(x + 398, y + 19, 4 + Mathf.Sin(Time.unscaledTime * 3), Mint);
                Right(x + 411, y, 85, 38, count > 0 ? $"{count}개 발견" : "검색 중", 16, Mint);
            }
            if (count == 0)
            {
                Center(x, y + 90, 496, 34, "아직 열린 방이 없어요", 19, Color.white);
                Center(x, y + 129, 496, 29, "목록은 자동으로 갱신돼요. IP로 직접 참가해도 돼요.", 15, Soft);
            }
            for (int i = 0; i < perPage && roomPage * perPage + i < count; i++)
            {
                var room = Lan.Rooms[roomPage * perPage + i];
                var row = new Rect(x, y + 50 + i * 60, 496, 54);
                bool join = !room.Playing && room.Humans < 10;
                bool over = join && row.Contains(Event.current.mousePosition);
                Fill(row, over ? Slate : Panel, 11);
                Disc(x + 17, row.y + 27, 4, join ? Mint : Soft);
                var title = string.IsNullOrWhiteSpace(room.Name) ? "버블 저택" : room.Name;
                Label(x + 32, row.y + 3, 288, 26, title, title.Length > 16 ? 14 : 17, Color.white, true);
                Label(x + 32, row.y + 27, 292, 23, room.Ip, 14, Soft);
                Center(x + 320, row.y, 74, 54, $"{room.Humans} / 10", 15, Soft);
                Center(x + 397, row.y, 94, 54, room.Playing ? "경기 중" : join ? "참가" : "정원 마감",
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

        private void Status(float x, float y, float width, string fallback)
        {
            var info = !string.IsNullOrWhiteSpace(Lan.Status);
            Center(x, y, width, 42, info ? Lan.Status : fallback, 16, info ? Gold : Soft);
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
