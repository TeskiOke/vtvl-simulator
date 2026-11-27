using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    [Header("Gauge Arcs")]
    public HUDArcGauge speedArc;
    public HUDArcGauge altitudeArc;
    public HUDArcGauge verticalSpeedArc;
    public HUDArcGauge gForceArc;

    [Header("Speed")]
    public TMP_Text speedValue;

    [Header("Altitude")]
    public TMP_Text altitudeValue;

    [Header("Vertical Speed")]
    public TMP_Text verticalSpeedValue;

    [Header("Fuel")]
    public TMP_Text fuelValue;
    public TMP_Text fuelKgValue;
    public UnityEngine.UI.Slider fuelBar;

    [Header("Fuel Warning")]
    public GameObject fuelWarning;

    [Header("G-Force")]
    public TMP_Text gForceValue;

    [Header("G-Force Warning")]
    public Image gForceWarning;

    void Awake()
    {
        FindFuelKgText();
        ResetToLaunchPadState();
    }

    void Start()
    {
        FindFuelKgText();
        ResetToLaunchPadState();
    }

    private void FindFuelKgText()
    {
        if (fuelKgValue == null)
        {
            Transform t = transform.Find("RightPanel/FuelPanel/weightValue");
            if (t != null) fuelKgValue = t.GetComponent<TMP_Text>();
        }
    }

    public void ResetToLaunchPadState()
    {
        SetSpeed(0f);
        SetAltitude(0f);
        SetVerticalSpeed(0f);
        SetFuel(100f, (float)DSTU.VTVL.PhysicsCore.RocketParameters.PropellantMassInitial);
        SetGForce(1.0f);
    }

    public void SetSpeed(float speed)
    {
        if (speedValue != null)
            speedValue.text = Mathf.RoundToInt(Mathf.Max(0f, speed)).ToString();

        if (speedArc != null)
            speedArc.SetValue(speed);
    }

    public void SetAltitude(float altitude)
    {
        if (altitudeValue != null)
            altitudeValue.text = Mathf.RoundToInt(Mathf.Max(0f, altitude)).ToString("N0");

        if (altitudeArc != null)
            altitudeArc.SetValue(altitude);
    }

    public void SetVerticalSpeed(float verticalSpeed)
    {
        if (verticalSpeedValue != null)
        {
            verticalSpeedValue.text = verticalSpeed >= 0
                ? "+" + verticalSpeed.ToString("0")
                : verticalSpeed.ToString("0");
        }

        if (verticalSpeedArc != null)
            verticalSpeedArc.SetValue(Mathf.Abs(verticalSpeed));
    }

    public void SetFuel(float fuel)
    {
        SetFuel(fuel, -1f);
    }

    public void SetFuel(float fuel, float fuelKg)
    {
        fuel = Mathf.Clamp(fuel, 0f, 100f);

        if (fuelValue != null)
        {
            fuelValue.text = Mathf.RoundToInt(fuel).ToString() + "%";

            // Скрываем дублирующий знак % в объекте FuelUnit
            Transform p = fuelValue.transform.parent;
            if (p != null)
            {
                Transform unit = p.Find("FuelUnit");
                if (unit != null && unit.gameObject.activeSelf)
                {
                    unit.gameObject.SetActive(false);
                }
            }
        }

        if (fuelKgValue != null && fuelKg >= 0f)
            fuelKgValue.text = $"{Mathf.RoundToInt(fuelKg):N0} кг";

        if (fuelBar != null)
            fuelBar.value = fuel;

        if (fuelWarning != null)
            fuelWarning.SetActive(fuel <= 20f);
    }

    public void SetGForce(float gForce)
    {
        gForce = Mathf.Clamp(gForce, 1f, 6f);

        if (gForceValue != null)
        {
            gForceValue.text = gForce.ToString("0.0");
        }

        if (gForceArc != null)
        {
            gForceArc.SetValue(gForce);
        }

        if (gForceWarning != null)
        {
            gForceWarning.gameObject.SetActive(gForce >= 5f);
        }
    }
}