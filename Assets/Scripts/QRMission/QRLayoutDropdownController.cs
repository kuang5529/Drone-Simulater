using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>QR 位置配置的下拉式選單（行為比照 CSVDropdownController：選完即隱藏；任務開始後也會隱藏）。</summary>
public class QRLayoutDropdownController : MonoBehaviour
{
    public TMP_Dropdown dropdown;
    public QRScanMissionManager manager;
    public Material uiMaterial;
    public bool hideAfterSelect = true;

    private void Start()
    {
        if (!dropdown || !manager) { enabled = false; return; }
        dropdown.ClearOptions();
        var options = new List<string>();
        for (int i = 0; i < manager.layouts.Count; i++)
            options.Add(manager.layouts[i] ? "QR " + manager.layouts[i].name.Replace("QRLayout_", "Layout ") : "QR Layout " + (i + 1));
        dropdown.AddOptions(options);
        dropdown.SetValueWithoutNotify(manager.selectedLayout);
        dropdown.onValueChanged.AddListener(OnChanged);
        SetTemplateMaterial();
    }

    private void Update()
    {
        if (manager && (manager.IsStartRequested || manager.IsStarted) && dropdown.gameObject.activeSelf)
        {
            dropdown.Hide();
            dropdown.gameObject.SetActive(false);
        }
    }

    private void OnChanged(int index)
    {
        manager.SelectLayout(index);
        if (hideAfterSelect) dropdown.gameObject.SetActive(false);
    }

    private void SetTemplateMaterial()
    {
        if (dropdown.template == null || uiMaterial == null) return;
        foreach (var img in dropdown.template.GetComponentsInChildren<Image>(true))
        {
            img.material = uiMaterial;
            if (img.sprite == null) img.color = Color.white;
        }
    }
}
