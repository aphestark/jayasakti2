using CommunityToolkit.Mvvm.Input;
using AndroidApps.Models;

namespace AndroidApps.PageModels;

public interface IProjectTaskPageModel
{
	IAsyncRelayCommand<ProjectTask> NavigateToTaskCommand { get; }
	bool IsBusy { get; }
}