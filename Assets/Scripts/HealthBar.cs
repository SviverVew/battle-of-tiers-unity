using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class HealthBar : MonoBehaviour
{
    public Health target;                  // assigned in inspector or set at runtime
    public Slider slider;                  // UI Slider (Fill image must be assigned)
    public Image fillImage;                // the Fill Image of the slider
    public Text hpText;                    // optional Text showing "cur / max"
    public bool followWorldSpace = true;
    public Vector3 worldOffset = new Vector3(0f, 1.2f, 0f);
    public bool hideWhenFull = false;      // hide bar when at full HP

    RectTransform rect;
    Camera mainCam;

    void Awake()
    {
        rect = GetComponent<RectTransform>();
        mainCam = Camera.main;
    }

    void Start()
    {
        if (target != null) Bind(target);
    }

    public void Bind(Health h)
    {
        target = h;
        if (slider != null)
        {
            slider.maxValue = Mathf.Max(1, h.maxHealth);
            slider.value = h.currentHealth;
        }
        UpdateVisuals(h.currentHealth);
        h.onHealthChanged.AddListener(UpdateVisuals);
    }

    void UpdateVisuals(int cur)
    {
        if (slider != null) slider.value = cur;
        if (hpText != null) hpText.text = $"{cur} / {target.maxHealth}";

        float t = (float)cur / (float)Mathf.Max(1, target.maxHealth);
        // color: green -> yellow -> red
        Color c;
        if (t > 0.5f) c = Color.Lerp(Color.yellow, Color.green, (t - 0.5f) / 0.5f);
        else c = Color.Lerp(Color.red, Color.yellow, t / 0.5f);
        if (fillImage != null) fillImage.color = c;

        gameObject.SetActive(!(hideWhenFull && cur >= target.maxHealth));
    }

    void LateUpdate()
    {
        if (!followWorldSpace || target == null || mainCam == null) return;
        Vector3 screenPos = mainCam.WorldToScreenPoint(target.transform.position + worldOffset);
        // if behind camera, hide
        if (screenPos.z < 0f) { if (gameObject.activeSelf) gameObject.SetActive(false); return; }
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        rect.position = screenPos;
    }
}