using UnityEngine;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CheckMinimapHeading()
        {
            var camera = match.ViewCamera.transform;
            var actor = match.Selected.transform;
            var savedFacing = actor.rotation;
            bool overview = match.Overview;
            try
            {
                match.Overview = false;
                actor.rotation = Quaternion.Euler(0, 117, 0);
                foreach (var yaw in new[] { 0f, 45f, 90f, 180f, 270f, 359f })
                foreach (var pitch in new[] { -79f, 0f, 82f })
                {
                    camera.rotation = Quaternion.Euler(pitch, yaw, 0);
                    float error = Mathf.DeltaAngle(MvpHud.MinimapHeading(match), yaw);
                    Require(Mathf.Abs(error) < .01f, $"minimap follows local yaw {yaw} at pitch {pitch}");
                }
                match.Overview = true;
                match.UpdateCamera();
                Require(Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(match), 117)) < .01f,
                    "overview arrow keeps actor heading independently of overhead camera");
            }
            finally
            {
                actor.rotation = savedFacing;
                match.Overview = overview;
                match.UpdateCamera();
            }
        }
    }
}
