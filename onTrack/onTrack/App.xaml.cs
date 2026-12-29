using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Input;

namespace onTrack
{
    public class AppStore
    {
        [JsonInclude]
        public TaskTree taskTree;
        [JsonInclude]
        public Settings settings;
    }
    public class Point2D
    {
        [JsonInclude]
        public int x;
        [JsonInclude]
        public int y;
    }
    public class Settings
    {
        // Timer
        [JsonInclude]
        public double Duration;
        // Reinforcement
        [JsonInclude]
        public string reinforcement;
        [JsonInclude]
        public int? timeToRespond;
        [JsonInclude]
        public int? minWordCount;
        // Audio
        [JsonInclude]
        public string alarmName;
        // Automations
        [JsonInclude]
        public bool afkModeEnabled;
        [JsonInclude]
        public bool autoPausePlayEnabled;
        [JsonInclude]
        public bool autoFocusEnabled;
        [JsonInclude]
        public Key? autoPauseKey;
        [JsonInclude]
        public Point2D? autoFocusClickLocation;
        [JsonInclude]
        public Point2D? autoPlayClickLocation;
    }

    public class TaskTree : INotifyPropertyChanged
    {
        TaskItem _Root;
        [JsonIgnore]
        public TaskItem Root { get { return _Root; } set { _Root = value; NotifyPropertyChanged("Root"); } }

        public ObservableCollection<TaskItem> Items { get; set; }
        [JsonInclude]
        public TaskItem? _CurrentTask;
        [JsonIgnore]
        public TaskItem? CurrentTask { 
            get { return _CurrentTask; } 
            set {
                var oldTask = CurrentTask;
                _CurrentTask = value;
                oldTask?.NotifyPropertyChanged("IsCurrentTask");
                CurrentTask?.NotifyPropertyChanged("IsCurrentTask");
                NotifyPropertyChanged();
            }
        }

        public TaskTree(TaskItem root)
        {
            _Root = root;
            Items = new ObservableCollection<TaskItem>();
            Items.Add(root);
        }

        public void SetParentOnChildTasks(TaskItem taskItem)
        {
            if (taskItem.Id.Equals(_CurrentTask.Id)) { 
                CurrentTask = taskItem; 
            }
            foreach (TaskItem t in taskItem.Children)
            {
                t.SetParent(taskItem);
                SetParentOnChildTasks(t);
            }
        }

        public void SetCurrentTask(TaskItem task)
        {
            CurrentTask = task;
        }

        public void SetInitialTask(TaskItem task)
        {
            if (CurrentTask != null)
            {
                CurrentTask.AddChild(task);
            }
            SetCurrentTask(task);
        }

        private void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
    public class TaskItem : INotifyPropertyChanged
    {
        [JsonInclude]
        public Guid Id = Guid.NewGuid();
        TaskItem? Parent;
        public ObservableCollection<TaskItem> Children { get; set; }
        string _Task = "";
        public string Task { 
            get { return _Task; } 
            set { _Task = value; NotifyPropertyChanged("Task"); } 
        }

        public bool IsCurrentTask {
            get {
                var taskTree = ((TaskTree?)Application.Current.Resources["taskList"]);
                return taskTree?.CurrentTask?.Equals(this) ?? false;
            }
        }

        [JsonInclude]
        public bool IsDone = false;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public TaskItem() 
        {
            Children = new ObservableCollection<TaskItem>();
        }

        TaskItem? GetUndoneChildTask()
        {
            foreach (var taskItem in Children)
            {
                if (!taskItem.IsDone)
                {
                    return taskItem;
                }
            }
            return null;
        }

        TaskItem BottomChild(TaskItem taskItem)
        {
            foreach (TaskItem task in taskItem.Children)
            {
                return BottomChild(task);
            }
            return taskItem;
        }

        public void FinishedTask(String? newTask = null)
        {
            var taskTree = ((TaskTree?)Application.Current.Resources["taskList"]);
            if ((!(Parent?.Equals(taskTree.CurrentTask)) ?? false) && newTask != null && !(newTask?.Equals("") ?? false))
            {
                var task = new TaskItem();
                task.Task = newTask;
                Parent?.AddChild(task);
                taskTree.CurrentTask.IsDone = true;
                taskTree.CurrentTask = task;
                return;
            }
            Parent?.ChildFinishedTask(this);
        }

        public void ChildFinishedTask(TaskItem Child)
        {
            Child.IsDone = true;
            var taskTree = ((TaskTree?)Application.Current.Resources["taskList"]);
            var undoneTask = GetUndoneChildTask();
            if (undoneTask != null)
            {
                var nextTask = BottomChild(undoneTask);
                taskTree.CurrentTask = nextTask;
                return;
            }
            taskTree.CurrentTask = this;
        }

        public void AddChild(TaskItem task)
        {
            Children.Add(task);
            task.Parent = this;
        }

        public void RemoveChild(TaskItem task)
        {
            if (task.IsCurrentTask)
            {
                ChildFinishedTask(task);
            }
            Children.Remove(task);
        }

        public void RemoveFromParent()
        {
            Parent?.RemoveChild(this);
        }

        public void SetTask(string task)
        {
            Task = task;
        }

        public void SetParent(TaskItem Parent)
        {
            this.Parent = Parent;
        }

        public void SwitchParent(TaskItem newParent)
        {
            var taskTree = ((TaskTree)Application.Current.Resources["taskList"]);
            var isCurrentTask = IsCurrentTask;
            RemoveFromParent();
            SetParent(newParent);
            newParent.AddChild(this);
            if (isCurrentTask)
            {
                taskTree.SetCurrentTask(isCurrentTask ? this : taskTree.CurrentTask!);
            }
        }

        public bool HasParent()
        {
            return Parent != null;
        }

        public bool IsDescendant(TaskItem Item)
        {
            if (!Item.HasParent())
            {
                return false;
            }
            else if (Item.Parent == this)
            {
                return true;
            }
            return IsDescendant(Item.Parent!);
        }

        public string GetTask()
        {
            return Task;
        }
    }

    public partial class App : Application {
        public App()
        {
            InitializeComponent();
        }

        void Save()
        {
            TaskTree taskTree = (TaskTree) Current.Resources["taskList"];
            Settings settings = new Settings();
            settings.Duration = onTrack.Main.Duration;
            settings.reinforcement = onTrack.Main.GetReinforcement().GetType().Name;
            settings.timeToRespond = onTrack.Main.TimeToRespond;
            settings.minWordCount = onTrack.Main.MinWordCount;
            settings.alarmName = onTrack.Main.GetAlarmName();
            settings.afkModeEnabled = onTrack.Main.AFKMode;
            settings.autoPausePlayEnabled = onTrack.Main.AutoPausePlay;
            settings.autoFocusEnabled = onTrack.Main.AutoFocus;
            if (onTrack.Main.AutoFocusClickLocation != null)
            {
                settings.autoFocusClickLocation = new Point2D() { x = onTrack.Main.AutoFocusClickLocation.x, y = onTrack.Main.AutoFocusClickLocation.y };
            }
            if (onTrack.Main.AutoPlayClickLocation != null)
            {
                settings.autoPlayClickLocation = new Point2D() { x = onTrack.Main.AutoPlayClickLocation.x, y = onTrack.Main.AutoPlayClickLocation.y };
            }
            settings.autoPauseKey = onTrack.Main.AutoPauseKey;
            AppStore store = new AppStore();
            store.taskTree = taskTree;
            store.settings = settings;

            string jsonString = JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true });
            string currentPath = Environment.CurrentDirectory;
            using (StreamWriter outputFile = new StreamWriter(Path.Combine(currentPath, "appStore.json")))
            {
                outputFile.WriteLine(jsonString);
            }
        }

        void Open()
        {
            try
            {
                string currentPath = Environment.CurrentDirectory;
                string jsonString;
                using (StreamReader sr = new StreamReader(Path.Combine(currentPath, "appStore.json")))
                {
                    jsonString = sr.ReadToEnd();
                }
                AppStore appStore = JsonSerializer.Deserialize<AppStore>(jsonString)!;

                TaskItem root = appStore.taskTree.Items[0];
                appStore.taskTree.SetParentOnChildTasks(root);
                Current.Resources.Add("taskList", appStore.taskTree);

                onTrack.Main.Duration = appStore.settings.Duration;
                onTrack.Main.AFKMode = appStore.settings.afkModeEnabled;
                onTrack.Main.AutoPausePlay = appStore.settings.autoPausePlayEnabled;
                onTrack.Main.AutoFocus = appStore.settings.autoFocusEnabled;
                onTrack.Main.AutoPauseKey = appStore.settings.autoPauseKey;
                onTrack.Main.TimeToRespond = appStore.settings.timeToRespond != null ? (int)appStore.settings.timeToRespond : onTrack.Main.TimeToRespond;
                onTrack.Main.MinWordCount = appStore.settings.minWordCount != null ? (int) appStore.settings.minWordCount : onTrack.Main.MinWordCount;
                onTrack.Main.SetReinforcement(appStore.settings.reinforcement);
                onTrack.Main.SetAlarmName(appStore.settings.alarmName);
                if (appStore.settings.autoFocusClickLocation != null)
                {
                    onTrack.Main.AutoFocusClickLocation = new Location(x: appStore.settings.autoFocusClickLocation!.x, y: appStore.settings.autoFocusClickLocation.y);
                }
                if (appStore.settings.autoPlayClickLocation != null)
                {
                    onTrack.Main.AutoPlayClickLocation = new Location(x: appStore.settings.autoPlayClickLocation!.x, y: appStore.settings.autoPlayClickLocation.y);
                }
            }
            catch
            {
                TaskItem parent = new TaskItem();
                parent.SetTask("Your Objective");
                TaskTree taskTree = new TaskTree(parent);
                taskTree.SetInitialTask(parent);
                Current.Resources.Add("taskList", taskTree);
            }
        }

        void Application_Exit(object sender, ExitEventArgs e)
        {
            this.Save();
        }

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            this.Open();
        }
    }
}