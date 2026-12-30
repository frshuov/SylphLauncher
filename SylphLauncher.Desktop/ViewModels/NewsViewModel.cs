using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class NewsViewModel : ViewModelBase
{
    private LauncherArticle[] _articles = [];
    private CancellationTokenSource? _fetch;
    private CancellationTokenSource? _read;
    [ObservableProperty] public partial int Category { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial LauncherArticle[] Articles { get; private set; } = [];
    [ObservableProperty] public partial LauncherArticle? Selected { get; set; }
    [ObservableProperty] public partial string Body { get; private set; } = "";

    partial void OnCategoryChanged(int value) => _ = LoadAsync();
    partial void OnSearchChanged(string value) => Filter();
    partial void OnSelectedChanged(LauncherArticle? value) => _ = ReadAsync(value);

    private void Filter()
    {
        Articles = _articles.Where(a => a.Title.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase)
            && (Category != 2 || a.Type == "release")).ToArray();
        Selected = Articles.FirstOrDefault();
        if (Selected == null)
            Body = "没有匹配的文章。";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task LoadAsync()
    {
        _fetch?.Cancel();
        using var fetch = _fetch = new CancellationTokenSource();
        Selected = null;
        _articles = Articles = [];
        Body = "正在下载文章列表…";
        try
        {
            var result = await LauncherContent.LoadAsync(Category != 0, fetch.Token);
            if (fetch.IsCancellationRequested) return;
            _articles = result;
            Filter();
        }
        catch (Exception ex)
        {
            if (!fetch.IsCancellationRequested) Body = ErrorMessages.For(ex);
        }
        finally
        {
            if (_fetch == fetch) _fetch = null;
        }
    }

    private async Task ReadAsync(LauncherArticle? item)
    {
        _read?.Cancel();
        if (item == null) return;
        using var read = _read = new CancellationTokenSource();
        Body = item.ShortText ?? "";
        try
        {
            var html = await LauncherContent.GetBodyHtmlAsync(item, read.Token);
            if (!read.IsCancellationRequested) Body = DisplayText.ArticleBody(item, html);
        }
        catch (Exception ex)
        {
            if (!read.IsCancellationRequested) Body = item.ShortText + "\n" + ErrorMessages.For(ex);
        }
        finally
        {
            if (_read == read) _read = null;
        }
    }

    [RelayCommand]
    private void Open()
    {
        try
        {
            if (Selected?.Link is { } link)
                Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Body = ex.Message;
        }
    }
}
