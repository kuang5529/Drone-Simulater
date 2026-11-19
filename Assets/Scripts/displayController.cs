using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class displayController : MonoBehaviour
{
    //void Start()
    //{
    //    //所有存在的屏幕
    //    for (int i = 0; i < Display.displays.Length; i++)
    //    {
    //        //開啟存在的顯示器，並激活
    //        Display.displays[i].Activate();
    //        Screen.SetResolution(Display.displays[i].renderingWidth, Display.displays[i].renderingHeight, true);
    //    }
    //}
    void Start()
    {
        Debug.Log($"Displays available: {Display.displays.Length}");
        for (int i = 0; i < Display.displays.Length; i++)
        {
            Debug.Log($"Display {i} active: {Display.displays[i].active}");
            if (!Display.displays[i].active)
                Display.displays[i].Activate();
        }
    }

}
