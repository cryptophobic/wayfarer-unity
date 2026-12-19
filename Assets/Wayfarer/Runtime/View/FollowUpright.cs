using UnityEngine;

namespace Wayfarer.View
{
    /// A thing held in a hand that stays upright (a crook, a pitchfork, a basket): it follows the
    /// hand bone wherever the hand goes but keeps its turn to the body, not the hand's (the
    /// Humanoid people's hand bones are turned so that a stick parented to them lies flat).
    [DefaultExecutionOrder(200)]   // once the arms are where the work has them (WorkPose)
    public sealed class FollowUpright : MonoBehaviour
    {
        Transform bone, body;
        Vector3 offset;      // from the hand, in the body's space
        Quaternion turn;     // in the body's space

        /// Keep the thing where it is now relative to the hand, upright with the body.
        public void Follow(Transform hand, Transform owner)
        {
            bone = hand;
            body = owner;
            var inv = Quaternion.Inverse(owner.rotation);
            offset = inv * (transform.position - hand.position);
            turn = inv * transform.rotation;
        }

        void LateUpdate()
        {
            if (bone == null || body == null) return;
            transform.SetPositionAndRotation(bone.position + body.rotation * offset, body.rotation * turn);
        }
    }
}
