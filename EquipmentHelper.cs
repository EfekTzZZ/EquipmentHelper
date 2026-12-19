using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Drawing;
using ExileCore2;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using ExileCore2.PoEMemory.MemoryObjects;
using Hexa.NET.ImGui;
using ItemFilterLibrary;
using Rect=ExileCore2.Shared.RectangleF;

namespace EquipmentHelper;

public class Options : ISettings
{
    public ToggleNode Enable {get;set;} = new(true);
    public bool Overlay {get;set;} = true;
    public bool Labels {get;set;} = true;
    public int Thickness {get;set;} = 3;
    public bool Automatic {get;set;}=true;
    public bool Magic {get;set;}=true;
    public bool Rare {get;set;}=true;
    public bool Score {get;set;}=true;
    public bool Details {get;set;}=false;
    public bool Review {get;set;}=false;
    public bool QualityOnly {get;set;}=true;
    public bool Checks {get;set;}=true;
    public int Mode {get;set;}=1;
    public Dictionary<string,int> Colors {get;set;}=new();
    public List<Group>? Groups {get;set;}
}

public partial class EquipmentHelper : BaseSettingsPlugin<Options>
{
    private List<Group> Groups => Settings.Groups ??= new(){Boots.Example()};
    private record Row(Rect Box,string Type,string Base, Dictionary<string,int> Values, string Raw,Result Rating);
    private readonly List<Row> rows=new();
    private readonly HashSet<long> seen=new();
    private long next;
    private int optionsHash;
    private readonly Dictionary<long,(long Until,string Path,Row Data)> cache=new();
    private readonly Dictionary<string,SortedSet<string>> learned=new();
    private string selected="Boots";
    private bool InScope(Row r)=>selected=="All equipment" || r.Type==selected;
    private string error="";
    private int hidden;
    private void Read(Entity e, Rect box)
    {
        if(e==null || box.Width<5 || box.Height<5 || !seen.Add(e.Address))return;
        try {
            string path=e.Metadata??"";
            if(string.IsNullOrEmpty(path))return;
            long now=Environment.TickCount64;
            if(cache.TryGetValue(e.Address,out var hit) && hit.Path==path && now<hit.Until){
                rows.Add(hit.Data with {Box=box});return;
            }
            string cls="";
            if(!path.Contains("/Boots",StringComparison.OrdinalIgnoreCase)){
                try{cls=GameController.Files.BaseItemTypes.Translate(e.Path)?.ClassName??"";}
                catch(Exception ex){error=ex.Message;}
            }
            string type=Gear.Classify(cls,path);
            if(db!=null && db.bases.TryGetValue(path,out var known) && (type=="" || type=="Other equipment"))type=known.category;
            if(type=="")return;
            var d=new ItemData(e,GameController);
            if(!d.IsIdentified){hidden++;return;}
            var raw=d.ItemStats.ToDictionary(k=>k.Key.ToString(),k=>k.Value);
            var v=Boots.Calculate(raw);
            var names=Boots.Names;
            v[names[12]]=(int)d.ArmourInfo.Armour;
            v[names[13]]=(int)d.ArmourInfo.Evasion;
            v[names[14]]=(int)d.ArmourInfo.ES;
            v[names[15]]=(int)d.ModsInfo.OpenPrefixCount;
            v[names[16]]=(int)d.ModsInfo.OpenSuffixCount;
            v[names[17]]=(int)d.ItemLevel;
            v[names[18]]=(int)d.ItemQuality;
            v[names[19]]=(int)d.SocketInfo.SocketNumber;
            v[names[20]]=d.IsCorrupted?1:0;
            Gear.Fill(v,raw);
            v[Gear.Extra[2]]=(int)d.Rarity;
            if(d.IsWeapon && d.DPS?.Total!=null){
                v[Gear.Extra[3]]=(int)d.DPS.Total.Avg;
                v[Gear.Extra[4]]=(int)(d.DPS.Physical?.Avg??0);
                v[Gear.Extra[5]]=(int)((d.DPS.Fire?.Avg??0)+(d.DPS.Cold?.Avg??0)+(d.DPS.Lightning?.Avg??0));
                v[Gear.Extra[6]]=(int)(d.DPS.Chaos?.Avg??0);
                if(d.AttackSpeed!=null)v[Gear.Extra[7]]=(int)Math.Round((double)d.AttackSpeed.Total*100);
            }
            if(!learned.TryGetValue(type,out var keys))learned[type]=keys=new();
            foreach(var k in raw.Keys)keys.Add("Raw / "+k);
            var row=new Row(box,type,d.BaseName,v,string.Join(", ",raw.Select(x=>x.Key+"="+x.Value)),Evaluate(d,path));
            rows.Add(row);
            cache[e.Address]=(now+750,path,row);
        }catch(Exception ex){error=ex.Message;}
    }
    private void Scan(Action scan)
    {
        try{scan();}catch(Exception ex){error=ex.Message;}
    }
    public override void Tick()
    {
        if(!Settings.Enable.Value){rows.Clear();return;}
        long now=Environment.TickCount64;
        int hash=HashCode.Combine(Settings.Automatic,Settings.Magic,Settings.Rare,Settings.Mode);
        if(hash!=optionsHash){optionsHash=hash;cache.Clear();next=0;}
        if(now<next)return;
        next=now+180;
        rows.Clear();seen.Clear();error="";hidden=0;
        foreach(var id in cache.Where(x=>x.Value.Until<=now).Select(x=>x.Key).ToArray())cache.Remove(id);
        var ui=GameController.IngameState.IngameUi;
        Scan(()=>{
            if(ui.InventoryPanel?.IsVisible==true)
                foreach(var x in GameController.IngameState.ServerData.PlayerInventories[0].Inventory.InventorySlotItems)
                    Read(x.Item,x.GetClientRect());
        });
        foreach(var panel in new[]{ui.StashElement,ui.GuildStashElement,ui.OfflineMerchantPanel})
            Scan(()=>{
                if(panel?.IsVisible==true && panel.VisibleStash?.VisibleInventoryItems is {} list)
                    foreach(var x in list)Read(x.Item,x.GetClientRectCache);
            });
        Scan(()=>{
            var merchant=ui.PurchaseWindowHideout?.TabContainer;
            if(merchant?.IsVisible==true && merchant.VisibleStash?.VisibleInventoryItems is {} list)
                foreach(var x in list)Read(x.Item,x.GetClientRectCache);
        });
    }
    public override unsafe void Render()
    {
        if(!Settings.Enable.Value || !Settings.Overlay || rows.Count==0)return;
        var draw=ImGui.GetForegroundDrawList();
        foreach(var row in rows)
        {
            var box=row.Box;
            var rating=row.Rating;
            int ix=rating==null?-1:Array.IndexOf(labels,rating.Label);
            if(rating?.Visible(Settings.QualityOnly,Settings.Checks,Settings.Review)!=true)ix=-1;
            var matches=Groups.Where(g=>g.Applies(row.Type)&&g.Accept(row.Values)).OrderByDescending(g=>g.Priority).ToArray();
            if(matches.Length>0||ix>=0){
                Graphics.DrawFrame(box,Color.FromArgb(matches.Length>0?matches[0].Color:Palette(ix)),Settings.Thickness);
                if(Settings.Labels){
                    int y=0;
                    foreach(var g in matches){
                        if(y+15>box.Height)break;
                        Tag(box,y,g.Name,g.Color);y+=16;
                    }
                    if(ix>=0){
                        var label=shortNames[ix]+(Settings.Score&&rating.Points>0?" "+rating.Points:"");
                        Tag(box,y+15<=box.Height?y:-16,label,Palette(ix));
                    }
                }
            }
            if(Settings.Details&&ix>=0){
                var mouse=ImGui.GetMousePos();
                if(mouse.X>=box.Left&&mouse.X<box.Right&&mouse.Y>=box.Top&&mouse.Y<box.Bottom){
                    var msg=row.Base+"   "+rating.Label+"  "+rating.Points+"\n"+rating.Detail;
                    var size=ImGui.CalcTextSize(msg)+new Vector2(16,12);
                    var pos=Vector2.Clamp(mouse+new Vector2(20,25),Vector2.Zero,Vector2.Max(Vector2.Zero,ImGui.GetIO().DisplaySize-size));
                    draw.AddRectFilled(pos,pos+size,0xf0221c19);
                    draw.AddText(ImGui.GetFont(),ImGui.GetFontSize(),pos+new Vector2(8,6),0xffffffff,msg);
                }
            }
        }
    }
    private static unsafe void Tag(Rect box,int y,string text,int color){
        var draw=ImGui.GetForegroundDrawList();
        var pos=new Vector2(box.Left+2,box.Top+2+y);
        float size=Math.Clamp((box.Width-4)*ImGui.GetFontSize()/Math.Max(1,ImGui.CalcTextSize(text).X),9f,14f);
        draw.AddRectFilled(pos,pos+new Vector2(box.Width-4,15),0xd0000000);
        draw.AddText(ImGui.GetFont(),size,pos,ImGui.ColorConvertFloat4ToU32(ToVec(Color.FromArgb(color))),text);
    }
    private static Vector4 ToVec(Color c)=>new(c.R/255f,c.G/255f,c.B/255f,1);
}
