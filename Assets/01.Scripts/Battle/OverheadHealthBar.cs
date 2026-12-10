using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class OverheadHealthBar : MonoBehaviour
{
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text healthText, statusText;

    public void SetHealth(int hp, int maxHP)
    {
        fill.fillAmount = Mathf.Clamp01((float)hp / maxHP);
        healthText.text = $"HP  {hp} / {maxHP}";
    }

    public void SetStatus(string status)
    {
        statusText.text = status;
    }
}
