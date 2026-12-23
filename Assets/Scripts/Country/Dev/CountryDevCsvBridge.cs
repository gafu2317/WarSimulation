using System;
using System.IO;
using System.Text;
using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public sealed class CountryDevCsvBridge : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void CountryDevCsv_Download(string filename, string content);
    [DllImport("__Internal")] private static extern void CountryDevCsv_Upload(string receiver, string method, string errorMethod);
    [DllImport("__Internal")] private static extern void CountryDevCsv_Copy(string content, string receiver, string okMethod, string errorMethod);
#endif

    private Action<string> _onLoaded;
    private Action<string> _onError;
    private Action<string> _onCopySuccess;
    private Action<string> _onCopyError;

    public void ExportFile(string defaultFileName, string csv, Action<string> onSuccess, Action<string> onError)
    {
        try
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("敵編成CSVを書き出す", "", defaultFileName, "csv");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, csv ?? "", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            onSuccess?.Invoke($"保存完了：{Path.GetFileName(path)}");
#elif UNITY_WEBGL
            CountryDevCsv_Download(defaultFileName, csv ?? "");
            onSuccess?.Invoke($"ダウンロード開始：{defaultFileName}");
#else
            string dir = Path.Combine(Application.persistentDataPath, "Dev");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, defaultFileName);
            File.WriteAllText(path, csv ?? "", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            onSuccess?.Invoke($"保存完了：{path}");
#endif
        }
        catch (Exception ex)
        {
            onError?.Invoke($"書き出し失敗：{ex.Message}");
        }
    }

    public void ImportFile(Action<string> onLoaded, Action<string> onError)
    {
        _onLoaded = onLoaded;
        _onError = onError;
        try
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("敵編成CSVを読み込む", "", "csv");
            if (string.IsNullOrEmpty(path)) return;
            string text = File.ReadAllText(path, Encoding.UTF8);
            onLoaded?.Invoke(text);
#elif UNITY_WEBGL
            CountryDevCsv_Upload(gameObject.name, nameof(OnWebGlCsvLoaded), nameof(OnWebGlCsvError));
#else
            string path = Path.Combine(Application.persistentDataPath, "Dev", "enemy_formations.csv");
            if (!File.Exists(path))
            {
                onError?.Invoke("保存済みCSVが見つからないため入力欄へ貼り付けて反映する");
                return;
            }
            onLoaded?.Invoke(File.ReadAllText(path, Encoding.UTF8));
#endif
        }
        catch (Exception ex)
        {
            onError?.Invoke($"読み込み失敗：{ex.Message}");
        }
    }

    public void CopyText(string text, Action<string> onSuccess, Action<string> onError)
    {
        _onCopySuccess = onSuccess;
        _onCopyError = onError;
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CountryDevCsv_Copy(text ?? "", gameObject.name, nameof(OnWebGlCopySuccess), nameof(OnWebGlCopyError));
#else
            GUIUtility.systemCopyBuffer = text ?? "";
            onSuccess?.Invoke("CSVテキストをクリップボードへコピーした");
#endif
        }
        catch (Exception)
        {
            onError?.Invoke("コピーできなかった（入力欄から手動でコピーできる）");
        }
    }

    private void OnWebGlCsvLoaded(string content) => _onLoaded?.Invoke(content);
    private void OnWebGlCsvError(string message) => _onError?.Invoke(message);
    private void OnWebGlCopySuccess(string message) => _onCopySuccess?.Invoke(message);
    private void OnWebGlCopyError(string message) => _onCopyError?.Invoke(message);
}
