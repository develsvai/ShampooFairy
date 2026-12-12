using UnityEngine.InputSystem;

namespace ShampooFairy.Mvp
{
    // Presentation only. Incapacitation is owned by combat (or the LAN host),
    // never by a spectator command, menu setting or a change of player seat.
    public sealed partial class MvpMatch
    {
        public bool Spectating => Running && Selected != null && !Selected.Alive;
        public MvpActor SpectatorTarget { get; private set; }
        private MvpActor Viewer => Spectating ? SpectatorTarget : Selected;
        private bool wasSpectating;

        private void ResetSpectator()
        {
            SpectatorTarget = null;
            wasSpectating = false;
        }

        private bool ReadSpectatorInput(Keyboard keyboard)
        {
            if (!Spectating) return false;
            SuspendMovement();
            // After focus loss a solo round waits for input, even while the player is stunned.
            bool previous = keyboard != null && (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame);
            bool next = keyboard != null && (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame);
            if (previous || next || Mouse.current?.leftButton.wasPressedThisFrame == true) wantsCursorLock = true;
            if (previous) CycleSpectator(-1);
            if (next) CycleSpectator(1);
            return true;
        }

        private void UpdateSpectator()
        {
            bool active = Spectating;
            if (active != wasSpectating)
            {
                wasSpectating = active;
                SpectatorTarget = null;
                StopPump();
                SuspendMovement();
                Overview = false;
                ResetMouseLook();
            }
            if (!active) SpectatorTarget = null;
            else if (SpectatorTarget == null || !SpectatorTarget.Alive ||
                     SpectatorTarget.IsVirus != Selected.IsVirus) CycleSpectator(1);
        }

        // Follow living teammates without transferring control or changing aim.
        private void CycleSpectator(int step)
        {
            if (!Spectating) return;
            int index = Actors.IndexOf(SpectatorTarget ?? Selected);
            SpectatorTarget = null;
            for (int i = 0; i < Actors.Count; i++)
            {
                index = (index + step + Actors.Count) % Actors.Count;
                var next = Actors[index];
                if (next.Alive && next.IsVirus == Selected.IsVirus)
                {
                    SpectatorTarget = next;
                    break;
                }
            }
        }
    }
}
