using UnityEngine;

namespace Guild
{
    /// <summary>Keeps a text readable from where the player stands.</summary>
    public class FaceCamera : MonoBehaviour
    {
        static Camera view;

        void LateUpdate() => Turn(transform);

        public static void Turn(Transform text)
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            Vector3 away = text.position - view.transform.position;
            if (away.sqrMagnitude > 0.01f) text.rotation = Quaternion.LookRotation(away);
        }
    }
}
