using UnityEditor;
using UnityEngine;

// Liga os controles de toque no Play do Editor, usando o mouse como dedo.
public static class MobileSetup
{
    private const string MenuPath = "BipRPG/Mobile/Testar Toque no Editor";

    [MenuItem(MenuPath)]
    private static void Alternar()
    {
        bool ligado = !EditorPrefs.GetBool(TouchControls.EditorPref, false);
        EditorPrefs.SetBool(TouchControls.EditorPref, ligado);
        Debug.Log(ligado
            ? "Controles de toque LIGADOS no Editor: no próximo Play, use o mouse como dedo."
            : "Controles de toque desligados no Editor.");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(TouchControls.EditorPref, false));
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
