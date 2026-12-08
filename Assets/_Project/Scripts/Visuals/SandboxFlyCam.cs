using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Visuals
{
    /// <summary>Временная свободная камера для арт-директинга Sandbox_Dev2 (WASD + Q/E + ПКМ-обзор). Не часть игры; заменится PlayerRig (Задача 1).</summary>
    public class SandboxFlyCam : MonoBehaviour
    {
        [SerializeField] float speed = 2.5f;
        [SerializeField] float fastMultiplier = 3f;
        [SerializeField] float lookSensitivity = 0.12f;

        float yaw, pitch;

        void Start()
        {
            var e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed) move += Vector3.back;
            if (kb.dKey.isPressed) move += Vector3.right;
            if (kb.aKey.isPressed) move += Vector3.left;
            if (kb.eKey.isPressed) move += Vector3.up;
            if (kb.qKey.isPressed) move += Vector3.down;

            float s = speed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
            transform.Translate(move.normalized * (s * Time.deltaTime), Space.Self);
        }
    }
}
