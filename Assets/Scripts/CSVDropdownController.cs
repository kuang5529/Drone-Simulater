using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class CSVDropdownController : MonoBehaviour
{
    public TMP_Dropdown dropdown;
    public ObstaclesManager ObstaclesManagerScript;
    public Material uiMaterial;

    void Start()
    {
        dropdown.ClearOptions();

        var options = new System.Collections.Generic.List<TMP_Dropdown.OptionData>
        {
            new TMP_Dropdown.OptionData("Test"),
            new TMP_Dropdown.OptionData("Layout 1"),
            new TMP_Dropdown.OptionData("Layout 2"),
            new TMP_Dropdown.OptionData("Layout 3"),
            new TMP_Dropdown.OptionData("Layout 4"),
        };

        dropdown.AddOptions(options);

        // 選項改變事件
        dropdown.onValueChanged.AddListener(OnDropdownChanged);
        ObstaclesManagerScript.SetCSVFileByIndex(0);

        SetTemplateMaterial();
    }

    void OnDropdownChanged(int index)
    {
        if (index != 0)
        {
            // 切換到其他 Layout 後，就取消 Layout 0 的預設效果
            dropdown.value = index;
        }

        ObstaclesManagerScript.SetCSVFileByIndex(index);

        // 一選擇選項就隱藏 Dropdown
        dropdown.gameObject.SetActive(false);
    }

    void SetTemplateMaterial()
    {
        if (dropdown.template == null) return;
        Image[] images = dropdown.template.GetComponentsInChildren<Image>(true);
        foreach (var img in images)
        {
            img.material = uiMaterial;
            if (img.sprite == null)
                img.color = Color.white;
        }
    }
}