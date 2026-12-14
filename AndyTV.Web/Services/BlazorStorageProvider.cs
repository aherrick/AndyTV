using AndyTV.Data.Services;
using Microsoft.JSInterop;

namespace AndyTV.Web.Services;

// The browser's localStorage, one string per file name. IStorageProvider is synchronous, which works
// here because WebAssembly runs .NET and JS in the same process. Storage the browser blocks or has
// filled never breaks the page: reads come back empty and a failed save is logged.
public class BlazorStorageProvider(IJSRuntime js) : IStorageProvider
{
    private readonly IJSInProcessRuntime _js = (IJSInProcessRuntime)js;

    public bool FileExists(string fileName)
    {
        try
        {
            return _js.Invoke<bool>("localStorage.hasOwnProperty", fileName);
        }
        catch (JSException)
        {
            return false;
        }
    }

    public string ReadText(string fileName)
    {
        try
        {
            return _js.Invoke<string>("localStorage.getItem", fileName) ?? string.Empty;
        }
        catch (JSException)
        {
            return string.Empty;
        }
    }

    public void WriteText(string fileName, string content)
    {
        try
        {
            _js.InvokeVoid("localStorage.setItem", fileName, content);
        }
        catch (JSException ex)
        {
            Console.WriteLine($"Could not save {fileName}: {ex.Message}");
        }
    }
}