using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum ARCondition { Basic, FPVAR, TPVAR, BothAR }

// One owner for which view displays AR. Geometry and warning detection are independent.
[DefaultExecutionOrder(1000)]
public class ARConditionController : MonoBehaviour
{
    public TMP_Dropdown dropdown;
    public Camera fpvCamera;
    public Camera tpvCamera;
    [SerializeField] private ARCondition initialCondition = ARCondition.Basic;

    public ARCondition CurrentCondition { get; private set; }
    public event Action<ARCondition> ConditionChanged;
    private int arMask;
    private int originalFPVMask;
    private int originalTPVMask;
    private bool initialized;

    private void Awake()
    {
        int layer = LayerMask.NameToLayer("TPV_AR");
        if (layer < 0 || !dropdown || !fpvCamera || !tpvCamera)
        {
            Debug.LogError("ARConditionController: assign FPV/TPV cameras, dropdown and TPV_AR layer.", this);
            enabled = false;
            return;
        }
        arMask = 1 << layer;
        originalFPVMask = fpvCamera.cullingMask;
        originalTPVMask = tpvCamera.cullingMask;
        fpvCamera.cullingMask &= ~arMask;
        tpvCamera.cullingMask &= ~arMask;
        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string> { "Basic", "FPVAR", "TPVAR", "BothAR" });
        initialized = true;
        SetCondition(initialCondition);
    }

    private void OnEnable()
    {
        if (!initialized) return;
        dropdown.onValueChanged.AddListener(OnDropdownChanged);
        SetCondition(CurrentCondition);
    }

    private void OnDisable()
    {
        if (!initialized) return;
        dropdown.onValueChanged.RemoveListener(OnDropdownChanged);
        SetViewVisible(fpvCamera, false);
        SetViewVisible(tpvCamera, false);
    }

    private void OnDestroy()
    {
        if (!initialized) return;
        if (fpvCamera) fpvCamera.cullingMask = originalFPVMask;
        if (tpvCamera) tpvCamera.cullingMask = originalTPVMask;
    }

    private void OnDropdownChanged(int index) => SetCondition((ARCondition)index);

    public void SetCondition(ARCondition condition)
    {
        if (!initialized || (int)condition < 0 || (int)condition > 3) return;
        bool changed = CurrentCondition != condition;
        CurrentCondition = condition;
        dropdown.SetValueWithoutNotify((int)condition);
        SetViewVisible(fpvCamera, condition == ARCondition.FPVAR || condition == ARCondition.BothAR);
        SetViewVisible(tpvCamera, condition == ARCondition.TPVAR || condition == ARCondition.BothAR);
        if (changed) ConditionChanged?.Invoke(condition);
    }

    // Render annotations with their own view's scene depth. A separate camera
    // that clears depth would make every fragment appear unoccluded.
    private void SetViewVisible(Camera view, bool visible)
    {
        if (view) view.cullingMask = visible ? view.cullingMask | arMask : view.cullingMask & ~arMask;
    }
}
