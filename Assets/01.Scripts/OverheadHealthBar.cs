using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class OverheadHealthBar : MonoBehaviour
{
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text healthText, statusText;

    public void Set(int hp, int maxHP, string status)
    {
        fill.fillAmount = Mathf.Clamp01((float)hp / maxHP);
        healthText.text = $"HP  {hp} / {maxHP}";
        statusText.text = status;
    }
}
