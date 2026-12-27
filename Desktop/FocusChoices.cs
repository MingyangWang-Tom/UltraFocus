using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UltraFocus;

public partial class Shell
{
    enum Picker { None, Profile, Timing, Custom }
    Picker picker;

    void OpenPicker(Picker next)
    {
        picker=next;
        Draw();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (picker!=Picker.None && e.Key==Key.Escape)
        {
            OpenPicker(picker==Picker.Custom ? Picker.Timing : Picker.None);
            e.Handled=true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    static string AccessCount(Profile p) =>
        $"{p.Apps.Count} app{(p.Apps.Count==1?"":"s")}  ·  {p.Sites.Count} site{(p.Sites.Count==1?"":"s")}";

    static string TimingDetail(Timing t) => t.Rounds==1 ? DurationText(t.Minutes)+"  ·  One round" :
        $"{t.Rounds} × {t.Minutes} min  ·  {t.BreakMinutes} min breaks";

    static Border TimingIcon() => new()
    {
        Child=Center(Icon("\uE916","Accent",22)), Background=B("Tint"), Width=46, Height=46, CornerRadius=new CornerRadius(14)
    };

    Button ChoiceCard(string category,string title,string detail,Border icon,Action click,bool? chosen=null)
    {
        var heading=Label(title,17,"Ink",true);
        heading.TextWrapping=TextWrapping.NoWrap;
        heading.TextTrimming=TextTrimming.CharacterEllipsis;
        var copy=Stack(heading,Space(Label(detail,13,"Muted"),top:3));
        if(chosen==null) copy.Children.Insert(0,Label(category,12,"Muted",true,2));
        var row=new DockPanel();
        row.Children.Add(Space(icon,right:12));
        row.Children.Add(copy);
        var button=Button(title,click);
        var end=chosen==true ? Icon("\uE73E","Accent",15) : Icon("\uE76C","Muted",12);
        button.Content=Pair(row,Space(end,left:5));
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Background=B(chosen==true?"Tint":"Surface");
        button.BorderBrush=B(chosen==true?"Accent":"Line");
        button.Padding=new Thickness(14,13,14,13);
        button.ToolTip=title+" · "+detail;
        AutomationProperties.SetName(button,category+" "+title+(chosen==true?" selected":""));
        AutomationProperties.SetHelpText(button,detail);
        return button;
    }

    FrameworkElement PickerPage(Profile profile,Timing current)
    {
        bool profiles=picker==Picker.Profile, custom=picker==Picker.Custom;
        string title=profiles?"Choose a profile":custom?"Custom timing":"Choose timing";
        string hint=profiles?"Profiles control which apps and websites you can use.":
            timingReadFailed?"Timing preferences are unavailable. Changes will last until you quit.":
            "UltraFocus remembers your timing for "+profile.Name+".";
        var back=Button(custom?"Back":"Cancel",()=>OpenPicker(custom?Picker.Timing:Picker.None));
        var content=Stack(Pair(Label(title,22,"Ink",true),back),Space(Label(hint,14,"Muted"),top:3,bottom:18));
        content.MaxWidth=custom?510:670;
        if(custom) content.Children.Add(CustomTiming(profile,current));
        else
        {
            var grid=new UniformGrid {Columns=2};
            void Add(Button button) => grid.Children.Add(Space(button,0,5,10,5));
            if(profiles)
            {
                foreach(var p in data.Profiles)
                    Add(ChoiceCard("Select profile",p.Name,AccessCount(p),ProfileIcon(p),()=>
                    {
                        UseProfile(p);
                        OpenPicker(Picker.None);
                    },profile.Id==p.Id));
                content.Children.Add(Space(grid,left:-5,right:-5));
                content.Children.Add(Center(Space(Button("Manage profiles",()=>{page="Profiles";Draw();}),top:8)));
            }
            else
            {
                Button Option(Timing t) => ChoiceCard("Select timing",t.Name,TimingDetail(t),TimingIcon(),()=>
                {
                    ApplyTimings(timings.Select(profile.Id,t));
                    OpenPicker(Picker.None);
                },current==t);
                foreach(var t in Timings.BuiltIns) Add(Option(t));
                Add(ChoiceCard("Edit","Custom",current.Name=="Custom"?TimingDetail(current):"Set rounds and breaks",
                    Card(Icon("\uE70F","Accent",20),12,"Tint",14),()=>OpenPicker(Picker.Custom),current.Name=="Custom"));
                content.Children.Add(Space(grid,left:-5,right:-5));
                if (timings.Saved.Count>0) content.Children.Add(Space(Label("Saved timings",15,"Ink",true),top:9,bottom:9));
                foreach(var saved in timings.Saved)
                {
                    var remove=Button("Remove",()=>
                    {
                        if(MessageBox.Show(this,$"Remove “{saved.Name}”? Profiles using it will keep the same duration as a custom timing.",
                            "Remove timing",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                        ApplyTimings(timings.Remove(saved));
                        Draw();
                    });
                    remove.VerticalAlignment=VerticalAlignment.Center;
                    AutomationProperties.SetName(remove,"Remove "+saved.Name);
                    content.Children.Add(Space(Pair(Option(saved),Space(remove,left:10)),bottom:8));
                }
            }
        }
        return Card(content,25);
    }

    FrameworkElement CustomTiming(Profile profile,Timing current)
    {
        int rounds=current.Rounds, gap=rounds==1?5:current.BreakMinutes;
        var minutes=Input(current.Minutes.ToString(),"Focus minutes per round");
        minutes.MaxLength=3;
        var name=Input("","New timing name");
        name.MaxLength=28;
        var summary=Label("",14,"Accent",true);
        Timing Draft(string title)
        {
            if (!int.TryParse(minutes.Text,out int value)) throw new ArgumentException("Enter minutes per round.");
            return new Timing(title,value,rounds,rounds==1?0:gap).Checked();
        }
        var apply=Button("Use timing",()=>
        {
            var next=string.IsNullOrWhiteSpace(name.Text) ? timings.Select(profile.Id,Draft("Custom")) :
                timings.Save(profile.Id,Draft(name.Text));
            ApplyTimings(next);
            OpenPicker(Picker.None);
        },true);
        apply.Height=46;
        void Refresh()
        {
            apply.Content=string.IsNullOrWhiteSpace(name.Text)?"Use timing":"Save and use timing";
            try
            {
                var value=Draft("Custom");
                summary.Text=TimingDetail(value)+"  ·  "+DurationText(value.Total)+" total";
                summary.Foreground=B("Accent");
                apply.IsEnabled=true;
            }
            catch(ArgumentException ex)
            {
                summary.Text=ex.Message;
                summary.Foreground=B("Bad");
                apply.IsEnabled=false;
            }
        }
        var fields=RoundFields(rounds,gap,(n,pause)=>{rounds=n;gap=pause;Refresh();});
        minutes.TextChanged+=(_,_)=>Refresh();
        name.TextChanged+=(_,_)=>Refresh();
        Refresh();
        return Stack(Field("Minutes per round",minutes),fields,Space(summary,18,0,22),
            Field("Name to save for other profiles (optional)",name),apply);
    }
}
