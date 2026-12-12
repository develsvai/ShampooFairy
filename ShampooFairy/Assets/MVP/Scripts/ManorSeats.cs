using System.Collections.Generic;
using System.Linq;

namespace ShampooFairy.Mvp
{
    internal enum LanStage { Home, Connecting, Lobby, Game, Solo }

    internal sealed class LanRoom
    {
        public string Ip, Name;
        public int Humans;
        public bool Playing;
        internal double Seen;
    }

    internal sealed class LanSeat
    {
        public int Id, Role, Preference = -1;
        public string Name;
        internal ManorInput Input;
        internal double LastInput;
        internal int Sequence, Applied;
        internal readonly Queue<(int sequence, ManorInput command)> Pending = new();

        public static LanSeat Bot(int role) => new LanSeat { Id = -1, Name = "봇", Role = role };
    }

    // The seat index is also the actor index. Rebuild only in the lobby, never during play.
    internal static class ManorSeats
    {
        public const int Capacity = 10;

        public static void Assign(List<LanSeat> seats)
        {
            var people = seats.Where(p => p.Id >= 0).OrderBy(p => p.Id).ToList();
            int viruses = people.Count >= 8 || people.Count(p => p.Preference == 4) > 1 ? 2 : 1;
            int fairies = System.Math.Clamp(System.Math.Max(people.Count - viruses,
                people.Count(p => p.Preference >= 0 && p.Preference < 4)), 4, 8);
            seats.Clear();
            for (int i = 0; i < fairies; i++) seats.Add(LanSeat.Bot(i % 4));
            for (int i = 0; i < viruses; i++) seats.Add(LanSeat.Bot(4));

            // Specific role, same team, then any available seat. Preserve join order for ties.
            for (int pass = 0; pass < 3; pass++)
            foreach (var p in people)
            {
                if (seats.Contains(p) || (pass < 2 && p.Preference < 0)) continue;
                int slot = seats.FindIndex(s => s.Id < 0 && (pass == 2 ||
                    (pass == 0 ? s.Role == p.Preference : (s.Role == 4) == (p.Preference == 4))));
                if (slot < 0) continue;
                p.Role = seats[slot].Role;
                seats[slot] = p;
            }
        }
    }
}
