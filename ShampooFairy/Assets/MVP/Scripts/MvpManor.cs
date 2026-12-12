using UnityEngine;

namespace ShampooFairy.Mvp
{
    // The supplied manor v10 room graph, snapped to the same 1.5 m cells as navigation.
    // Blueprint coordinates start at the north-west corner, with rows increasing south.
    public static class MvpManor
    {
        public static readonly string[] Names = {
            "서관 응접실", "드레스룸", "실내 정원", "서관 침실", "서관 휴게실", "서관 주방", "서관 작업실",
            "오락실", "북관 라운지", "북쪽 회랑", "중앙 주방", "대식당", "북동 침실", "다락 창고",
            "동쪽 회랑", "민트 침실", "산호 침실", "거품 욕실", "남쪽 회랑", "안방", "서재", "작업실",
            "라벤더 침실", "동남 회랑", "아이 방", "손님방", "세탁실", "북쪽 데크", "서쪽 데크", "남쪽 데크"
        };

        private static readonly int[,] Rooms = Build();

        private static int[,] Build()
        {
            int[,] rooms = new int[60,40];
            void Fill(int id, int left, int top, int right, int bottom)
            {
                for (int x = left; x < right; x++)
                for (int y = top; y < bottom; y++) rooms[x,y] = id + 1;
            }

            Fill(27,4,1,20,6); Fill(28,1,1,4,29); Fill(29,1,29,20,37);
            Fill(0,4,6,20,20); Fill(1,4,15,9,20); Fill(2,13,13,20,20);
            Fill(3,4,20,13,29); Fill(4,13,20,20,27); Fill(5,4,29,13,34); Fill(6,13,27,20,34);
            Fill(7,20,2,30,9); Fill(8,30,2,40,9); Fill(9,20,9,40,13);
            Fill(10,20,13,27,20); Fill(11,27,13,40,20);
            Fill(12,40,3,51,9); Fill(13,51,1,59,9);
            Fill(14,40,9,51,13); Fill(14,47,13,51,20);
            Fill(15,40,13,47,20); Fill(16,51,15,59,20); Fill(17,51,9,59,15);
            Fill(18,20,20,24,32); Fill(19,24,20,33,32); Fill(20,33,20,40,28);
            Fill(21,33,28,40,35); Fill(22,40,20,47,28);
            Fill(23,47,20,51,40); Fill(23,40,28,53,32);
            Fill(24,51,20,59,30); Fill(25,40,32,47,40); Fill(26,51,30,59,40);
            return rooms;
        }

        public static int RoomIndex(int column, int row) =>
            column < 0 || column >= 60 || row < 0 || row >= 40 ? -1 : Rooms[column,row] - 1;

        public static string RoomName(Vector3 world)
        {
            int i = RoomIndex(Mathf.FloorToInt((world.x + 45) / 1.5f), Mathf.FloorToInt((30 - world.z) / 1.5f));
            return i < 0 ? "버블 저택" : Names[i];
        }

        public static Vector3 Point(float column, float row) => new Vector3(column * 1.5f - 45, 0, 30 - row * 1.5f);
    }
}
