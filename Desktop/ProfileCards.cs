using System.Windows.Controls.Primitives;
using System.Windows.Automation;

namespace UltraFocus;

public partial class Shell
{
    static readonly (string Name,string Day,string Night)[] colors =
    [
        ("Iris","#5A48CA","#B9B1FF"), ("Teal","#087261","#61DBBE"), ("Blue","#1C61B7","#8EBCFF"),
        ("Berry","#AC386B","#FF9BC6"), ("Amber","#94500D","#FFBC72"), ("Plum","#853BA6","#DE9AFF")
    ];
    static readonly (string Name,string Glyph)[] symbols =
    [
        ("Study","\uE8F1"), ("Code","\uE943"), ("Work","\uE821"), ("Write","\uE70F"),
        ("Read","\uE82D"), ("Ideas","\uE8BC"), ("Star","\uE735"), ("Time","\uE916")
    ];

    int ProfileStyle(Profile p,int value,int count)
    {
        if (value>=0 && value<count) return value;
        return Math.Max(0,data.Profiles.FindIndex(x=>x.Id==p.Id))%count;
    }
    Brush Tone(int number,bool tint=false)
    {
        var color=colors[number];
        var brush=ColorOf(dark?color.Night:color.Day);
        if (tint) brush.Opacity=dark?.17:.10;
        return brush;
    }
    Brush Tone(Profile p,bool tint=false)=>Tone(ProfileStyle(p,p.Accent,colors.Length),tint);
    Border ProfileIcon(Profile p)
    {
        var icon=Icon(symbols[ProfileStyle(p,p.Symbol,symbols.Length)].Glyph,"Ink",22);
        icon.Foreground=Tone(p);
        return new Border { Child=Center(icon), Width=46, Height=46, Background=Tone(p,true), CornerRadius=new CornerRadius(14) };
    }
    void UseProfile(Profile p)
    {
        selected=p.Id;
        minutes=p.Minutes;
        rounds=p.Rounds;
        breakMinutes=p.Rounds==1?5:p.BreakMinutes;
        editingMinutes=false;
        rhythm=p.Rounds>1?"Profile default":"Single round";
    }
    void EditProfile(Profile? p)
    {
        draft=p==null?null:Json.Copy(p);
        Draw();
    }
    string CopyName(Profile p)
    {
        string stem=p.Name[..Math.Min(48,p.Name.Length)];
        string name=stem+" copy";
        for (int i=2;data.Profiles.Any(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));i++)
            name=stem+" copy "+i;
        return name;
    }
    FrameworkElement ProfileGallery()
    {
        var cards=new UniformGrid { Columns=2 };
        foreach(var p in data.Profiles)
        {
            var title=Label(p.Name,20,"Ink",true);
            title.TextWrapping=TextWrapping.NoWrap;
            title.TextTrimming=TextTrimming.CharacterEllipsis;
            title.ToolTip=p.Name;
            var timing=p.Rounds==1 ? DurationText(p.Minutes)+" focus" :
                $"{p.Rounds} × {p.Minutes} min  ·  {p.BreakMinutes} min breaks";
            var header=new DockPanel();
            header.Children.Add(Space(ProfileIcon(p),right:13));
            header.Children.Add(Stack(title,Space(Label(timing,13,"Muted"),top:3)));
            var icons=Row();
            foreach (var app in p.Apps.Take(5))
                icons.Children.Add(Space(AppImage(app,22),right:8));
            foreach(var site in p.Sites.Take(Math.Max(0,5-p.Apps.Count)))
                icons.Children.Add(Space(SiteImage(site),right:8));
            if (p.Apps.Count+p.Sites.Count>5) icons.Children.Add(Label("+"+(p.Apps.Count+p.Sites.Count-5),13,"Muted",true));
            var counts=Label($"{p.Apps.Count} app{(p.Apps.Count==1?"":"s")}  ·  {p.Sites.Count} site{(p.Sites.Count==1?"":"s")}",13,"Muted",true);
            var iconRow=Pair(icons,counts);
            iconRow.MinHeight=26;
            if (p.Apps.Count+p.Sites.Count==0) icons.Children.Add(Label("No access selected",13,"Muted"));
            var duplicate=Button("Duplicate",()=>EditProfile(p.Duplicate(CopyName(p)) with
            {
                Accent=ProfileStyle(p,p.Accent,colors.Length),
                Symbol=ProfileStyle(p,p.Symbol,symbols.Length)
            }));
            var start=Button("Start",()=>
            {
                UseProfile(p);
                if (data.Mode==Enforcement.Unconfigured) { page="Settings"; Draw(); return; }
                Send(new("start",p.Id,p.Minutes,Rounds:p.Rounds,BreakMinutes:p.BreakMinutes));
            },true);
            start.ToolTip="Start "+p.Name+" now using its saved timing.";
            var edit=Button("Edit",()=>EditProfile(p));
            foreach(var b in new[]{edit,duplicate,start})
                AutomationProperties.SetName(b,b.Content+" "+p.Name);
            var actions=Pair(Row(edit,Space(duplicate,left:7)),start);
            var card=Card(Stack(header,Space(iconRow,20,0,19),actions),19);
            cards.Children.Add(Space(card,0,7,14,7));
        }
        var add=Button("+  New profile",()=>EditProfile(Profile.New() with
            {Accent=data.Profiles.Count%colors.Length, Symbol=data.Profiles.Count%symbols.Length}),true);
        var intro=Pair(Label("Choose a profile to start with its saved timing.",14,"Muted"),add);
        return Stack(Space(intro,bottom:18),Space(cards,right:-7,left:-7));
    }

    FrameworkElement StylePicker(Profile profile,Action<int,int> update)
    {
        int color=ProfileStyle(profile,profile.Accent,colors.Length);
        int symbol=ProfileStyle(profile,profile.Symbol,symbols.Length);
        var palette=Row();
        var marks=Row();
        void Refresh()
        {
            palette.Children.Clear();
            marks.Children.Clear();
            for(int n=0;n<colors.Length;n++)
            {
                int i=n;
                var button=Button(colors[i].Name,()=>{color=i;Refresh();});
                button.Background=Tone(i);
                button.Content=color==i?Icon("\uE73E","Surface",15):null;
                button.Width=32;button.Height=32;button.Padding=new Thickness(0);
                button.ToolTip=colors[i].Name;
                AutomationProperties.SetName(button,colors[i].Name+(color==i?" selected":""));
                palette.Children.Add(Space(button,right:6));
            }
            for (int n=0;n<symbols.Length;n++)
            {
                int i=n;
                var button=Button(symbols[i].Name,()=>{symbol=i;Refresh();});
                var icon=Icon(symbols[i].Glyph,"Muted",16);
                if (symbol==i) {icon.Foreground=Tone(color);button.BorderBrush=Tone(color);button.Background=Tone(color,true);}
                button.Width=32; button.Height=32; button.Padding=new Thickness(0);
                button.Content=icon;
                button.ToolTip=symbols[i].Name;
                AutomationProperties.SetName(button,symbols[i].Name+(symbol==i?" selected":""));
                marks.Children.Add(Space(button,right:5));
            }
            update(color,symbol);
        }
        Refresh();
        return Pair(Field("Color",palette),Field("Icon",marks));
    }
}
