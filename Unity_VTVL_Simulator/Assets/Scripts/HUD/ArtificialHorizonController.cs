using UnityEngine;
using UnityEngine.InputSystem;

public class ArtificialHorizonController : MonoBehaviour
{
    [Header("Horizon")]
    public RectTransform horizonContent;

    public TMPro.TMP_Text rollValue;

    [Header("Settings")]
    public float pitch = 0f;
    public float pixelsPerDegree = 4f;
    public float roll = 0f;

    [Header("Keyboard Control")]
    public float pitchSpeed = 20f;
    public float rollSpeed = 60f;
    public bool isDrivenByTelemetry = false;

    public void SetAttitude(float newPitch, float newRoll)
    {
        isDrivenByTelemetry = true;
        pitch = Mathf.Clamp(newPitch, -30f, 30f);
        roll = Mathf.Clamp(newRoll, -45f, 45f);
    }

    void Update()
    {
        if (!isDrivenByTelemetry)
        {
            // PITCH — W / S
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) pitch += pitchSpeed * Time.deltaTime;
                if (Keyboard.current.sKey.isPressed) pitch -= pitchSpeed * Time.deltaTime;
                if (Keyboard.current.aKey.isPressed) roll -= rollSpeed * Time.deltaTime;
                if (Keyboard.current.dKey.isPressed) roll += rollSpeed * Time.deltaTime;
            }
            else
            {
                if (Input.GetKey(KeyCode.W)) pitch += pitchSpeed * Time.deltaTime;
                if (Input.GetKey(KeyCode.S)) pitch -= pitchSpeed * Time.deltaTime;
                if (Input.GetKey(KeyCode.A)) roll -= rollSpeed * Time.deltaTime;
                if (Input.GetKey(KeyCode.D)) roll += rollSpeed * Time.deltaTime;
            }

            // LIMITS
            pitch = Mathf.Clamp(pitch, -30f, 30f);
            roll = Mathf.Clamp(roll, -45f, 45f);
        }

        // MOVE HORIZON
        float y = -pitch * pixelsPerDegree;
        horizonContent.anchoredPosition = new Vector2(0f, y);

        // ROTATE HORIZON
        horizonContent.localRotation = Quaternion.Euler(0f, 0f, roll);

        // ROLL VALUE
        if (rollValue != null)
        {
            rollValue.text = Mathf.RoundToInt(roll) + "°";
        }
    }
}