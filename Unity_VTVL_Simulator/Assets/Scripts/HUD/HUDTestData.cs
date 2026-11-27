using UnityEngine;

/// <summary>
/// Тестовый генератор отключен. В симуляторе работает реальная телеметрия RK4 из HUDTelemetryBridge.
/// </summary>
public class HUDTestData : MonoBehaviour
{
    public HUDController hud;

    void Awake()
    {
        enabled = false;
    }

    void Update()
    {
        // Отключено: реальная физика питает интерфейс через HUDTelemetryBridge
    }
}