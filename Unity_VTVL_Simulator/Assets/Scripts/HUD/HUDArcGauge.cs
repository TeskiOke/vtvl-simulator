using UnityEngine;
using UnityEngine.UI;

public class HUDArcGauge : MonoBehaviour
{
    [Header("Arc")]
    public Image arc;

    [Header("Range")]
    public float minValue = 0f;
    public float maxValue = 6f;

    [Header("Colors")]
    public Color lowColor = new Color(0.2f, 0.88f, 1.0f, 0.95f);      // Cyan (номинал 1G)
    public Color mediumColor = new Color(1.0f, 0.82f, 0.2f, 0.95f);   // Amber (3.0-4.5G)
    public Color highColor = new Color(1.0f, 0.25f, 0.25f, 1.0f);      // Red (>4.5G)

    private bool _isGForceGauge = false;

    private void Awake()
    {
        _isGForceGauge = gameObject.name.Contains("GForce") || (arc != null && arc.gameObject.name.Contains("GForce"));
        if (_isGForceGauge)
        {
            // Для перегрузки переопределяем цвета инспектора, если они были сохранены как красные
            lowColor = new Color(0.2f, 0.88f, 1.0f, 0.95f);
            mediumColor = new Color(1.0f, 0.82f, 0.2f, 0.95f);
            highColor = new Color(1.0f, 0.25f, 0.25f, 1.0f);
        }
    }

    public void SetValue(float value)
    {
        value = Mathf.Clamp(value, minValue, maxValue);

        float normalized = Mathf.InverseLerp(
            minValue,
            maxValue,
            value
        );

        if (arc != null)
        {
            arc.fillAmount = normalized;

            if (_isGForceGauge)
            {
                // Градация перегрузки:
                // 1.0G - 3.0G: штатный полет -> высокотехнологичный циан
                // 3.0G - 4.5G: высокая перегрузка -> янтарный
                // > 4.5G: критический предел прочности (5.0G) -> тревожный красный
                if (value <= 3.0f)
                {
                    arc.color = lowColor;
                }
                else if (value <= 4.5f)
                {
                    float t = Mathf.InverseLerp(3.0f, 4.5f, value);
                    arc.color = Color.Lerp(lowColor, mediumColor, t);
                }
                else
                {
                    float t = Mathf.InverseLerp(4.5f, maxValue, value);
                    arc.color = Color.Lerp(mediumColor, highColor, t);
                }
            }
            else
            {
                if (normalized < 0.5f)
                {
                    arc.color = Color.Lerp(
                        lowColor,
                        mediumColor,
                        normalized * 2f
                    );
                }
                else
                {
                    arc.color = Color.Lerp(
                        mediumColor,
                        highColor,
                        (normalized - 0.5f) * 2f
                    );
                }
            }
        }
    }
}