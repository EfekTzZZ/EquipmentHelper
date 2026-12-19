using System;
using System.Collections.Generic;
using System.Linq;

namespace EquipmentHelper;

public class Rule
{
    public string Stat { get; set; } = "";
    public int Role { get; set; }
    public int Min { get; set; } = 1;
    public int? Max { get; set; }
    public bool Pass(Dictionary<string,int> values) =>
        values.TryGetValue(Stat, out var n) && n >= Min && (!Max.HasValue || n <= Max.Value);
}

public class Group
{
    public string Category {get;set;} = "Boots";
    public bool Applies(string type)=>Category==type || Category=="All equipment";
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New Group";
    public bool Enabled { get; set; } = true;
    public bool Priority { get; set; }
    public int Color { get; set; } = unchecked((int)0xff36cdfa);
    public int Matches { get; set; } = 1;
    public int Required { get; set; } = 1;
    public List<Rule> Rules { get; set; } = new();
    public bool Accept(Dictionary<string,int> values)
    {
        int a=0,b=0,na=0,nb=0;
        foreach(var r in Rules)
        {
            bool yes=r.Pass(values);
            if(r.Role==0){na++; if(yes)a++;}
            if(r.Role==1){nb++; if(yes)b++;}
            if(r.Role==2 && yes)return false;
        }
        return Enabled && na+nb>0 && (na==0 || a>=Matches) && (nb==0 || b>=Required);
    }
}

public static class Boots
{
    public static readonly string[] Names = {
        "Movement Speed %","Maximum Life","Maximum Mana","Total Elemental Resistance %",
        "Fire Resistance %","Cold Resistance %","Lightning Resistance %","Chaos Resistance %",
        "Item Rarity %","Strength","Dexterity","Intelligence","Armour","Evasion","Energy Shield",
        "Open Prefixes","Open Suffixes","Item Level","Quality %","Sockets","Corrupted (0/1)" };
    public static Group Example() => new Group { Name="35 MS + 130 Life", Matches=2,
        Color=unchecked((int)0xff42ea91), Rules=new() {
        new Rule {Stat=Names[0], Min=35}, new Rule {Stat=Names[1], Min=130} } };
    public static Dictionary<string,int> Calculate(Dictionary<string,int> raw)
    {
        int V(string key)=>raw.GetValueOrDefault(key);
        int all=V("BaseResistAllElementsPct")+V("ResistAllElementsPct")+V("ElementalDamageResistancePct");
        int Res(string element)=>all+V("Base"+element+"DamageResistancePct")+V(element+"DamageResistancePct");
        int Attr(string name)=>V("Base"+name)+V("Additional"+name)+V("BaseAllAttributes")+V("AdditionalAllAttributes");
        return new() {
            [Names[0]]=V("BaseMovementVelocityPct"),
            [Names[1]]=V("BaseMaximumLife"), [Names[2]]=V("BaseMaximumMana"),
            [Names[3]]=Res("Fire")+Res("Cold")+Res("Lightning"),
            [Names[4]]=Res("Fire"), [Names[5]]=Res("Cold"), [Names[6]]=Res("Lightning"),
            [Names[7]]=V("BaseChaosDamageResistancePct")+V("ChaosDamageResistancePct"),
            [Names[8]]=V("BaseKilledMonsterDroppedItemRarityPct")+V("KilledMonsterDroppedItemRarityPct"),
            [Names[9]]=Attr("Strength"),[Names[10]]=Attr("Dexterity"),[Names[11]]=Attr("Intelligence")
        };
    }
}

public static class Gear
{
    public static readonly string[] Types={"All equipment","Boots","Gloves","Helmets","Body Armours","Rings","Amulets","Belts",
        "Quivers","Bows","Crossbows","Wands","Sceptres","Staves","Quarterstaves","Daggers","Claws","Spears","Flails","Traps","Talismans",
        "One Hand Swords","Two Hand Swords","One Hand Axes","Two Hand Axes","One Hand Maces","Two Hand Maces",
        "Tower Shields","Targes","Bucklers","Crest Shields","Shields","Foci","Jewels","Life Flasks","Mana Flasks","Charms","Other equipment"};
    static string Clean(string s)=>new string(s.Where(char.IsLetter).ToArray()).ToLowerInvariant().Replace("handed","hand").Replace("armor","armour").Replace("scepter","sceptre");
    static readonly Dictionary<string,string> Lookup=Build();
    static Dictionary<string,string> Build(){
        var map=new Dictionary<string,string>();
        foreach(var type in Types.Skip(1)){
            string k=Clean(type);map[k]=type;map[k.TrimEnd('s')]=type;
            if(k.EndsWith("axes"))map[k.Substring(0,k.Length-1)] =type;
        }
        foreach(var pair in new[]{("staff","Staves"),("warstaff","Quarterstaves"),("quarterstaff","Quarterstaves"),("focus","Foci"),("focuses","Foci"),("abyssjewel","Jewels"),("timelessjewel","Jewels"),("fishingrod","Other equipment")})map[pair.Item1]=pair.Item2;
        return map;
    }
    public static string Classify(string cls,string path){
        string key=Clean(cls??"");
        if(Lookup.TryGetValue(key,out var direct)&&direct!="Shields")return direct;
        if(key.EndsWith("jewel"))return "Jewels";
        if(key.EndsWith("charm"))return "Charms";
        var parts=path.Split('/');
        for(int i=parts.Length-1;i>=0;i--){
            var x=Clean(parts[i]);
            if(x.StartsWith("boot"))return "Boots";
            if(x.StartsWith("lifeflask"))return "Life Flasks";
            if(x.StartsWith("manaflask"))return "Mana Flasks";
            if(Lookup.TryGetValue(x,out var t))return t;
        }
        if(direct=="Shields")return direct;
        return new[]{"Weapons","Armours","Armors","Accessories","Flasks","Offhands"}.Any(k=>path.Contains("/"+k+"/",StringComparison.OrdinalIgnoreCase))?"Other equipment":"";
    }
    public static readonly Dictionary<string,string> Fields=new(){
        ["Armour % (local)"]="LocalPhysicalDamageReductionRatingPct",
        ["Armour % (global)"]="PhysicalDamageReductionRatingPct",["Evasion % (global)"]="EvasionRatingPct",
        ["Energy Shield % (global)"]="MaximumEnergyShieldPct",["Block Chance % (local)"]="LocalBlockChancePct",
        ["Stun Threshold %"]="StunThresholdPct",["Trap Damage %"]="TrapDamagePct",
        ["Attack Damage %"]="AttackDamagePct",["Elemental Damage with Weapons %"]="WeaponElementalDamagePct LocalAttacksWithThisWeaponElementalDamagePct",
        ["Skill Effect Duration %"]="SkillEffectDurationPct",["Flask Duration %"]="FlaskDurationPct LocalFlaskDurationPct",
        ["Spirit"]="BaseSpirit LocalSpirit Spirit",["Accuracy"]="AccuracyRating LocalAccuracyRating",
        ["Attack Speed %"]="AttackSpeedPct LocalAttackSpeedPct",["Cast Speed %"]="BaseCastSpeedPct",
        ["Critical Hit Chance % (increased)"]="CriticalStrikeChancePct LocalCriticalStrikeChancePct",
        ["Critical Damage Bonus (raw)"]="BaseCriticalStrikeMultiplier LocalCriticalStrikeMultiplier",
        ["Spell Critical Chance %"]="SpellCriticalStrikeChancePct",
        ["Projectile Speed %"]="BaseProjectileSpeedPct LocalProjectileSpeedPct ProjectileSpeedPct",
        ["Projectile Damage %"]="ProjectileDamagePct",["Spell Damage %"]="SpellDamagePct",
        ["Physical Damage %"]="PhysicalDamagePct LocalPhysicalDamagePct",["Elemental Damage %"]="ElementalDamagePct",
        ["Fire Damage %"]="FireDamagePct",["Cold Damage %"]="ColdDamagePct",["Lightning Damage %"]="LightningDamagePct",
        ["Chaos Damage %"]="ChaosDamagePct",["Mana Regeneration %"]="ManaRegenerationRatePct",
        ["Life Regeneration / min"]="BaseLifeRegenerationRatePerMinute",["Maximum Life %"]="MaximumLifePct",
        ["Maximum Mana %"]="MaximumManaPct",["Energy Shield % (local)"]="LocalEnergyShieldPct",
        ["Evasion % (local)"]="LocalEvasionRatingPct",["Block Chance % (added)"]="LocalAdditionalBlockChancePct",
        ["Charm Slots (mods)"]="LocalCharmSlots LocalAdditionalCharmSlots",
        ["Flask Charges Used % (signed)"]="FlaskChargesUsedPct",
        ["Life Recovery (flask mod)"]="LocalFlaskLifeToRecover",["Mana Recovery (flask mod)"]="LocalFlaskManaToRecover"
    };
    public static readonly string[] Extra={"Total Resistance incl. Chaos %","Total Attributes","Rarity (0 Normal - 3 Unique)","Weapon DPS","Physical DPS","Elemental DPS","Chaos DPS","Attacks/sec x100"};
    static Gear(){
        foreach(var skill in new[]{"All","Projectile","Spell","Melee","Minion","Bow","Crossbow","Trap","Fire","Cold","Lightning","Physical","Chaos","FireSpell","ColdSpell","LightningSpell","ChaosSpell","PhysicalSpell"})
            Fields[skill+" Skill Levels"]=skill+"SkillGemLevel";
        foreach(var element in new[]{"Physical","Fire","Cold","Lightning","Chaos"})
            foreach(var end in new[]{"Minimum","Maximum"})
                Fields["Added "+element+" "+end+" (attack)"]=string.Join(" ",new[]{"Local","Attack","Global"}.Select(p=>p+end+"Added"+element+"Damage"));
    }
    public static IEnumerable<string> Suggested(string type){
        if(type=="All equipment")return Extra.Concat(NamesForAll());
        string[] top=type switch{
            "Bows" or "Crossbows" or "Quivers" => new[]{"Projectile Skill Levels","Attack Speed %","Projectile Damage %","Projectile Speed %"},
            "Amulets" or "Sceptres" => new[]{"Spirit","Projectile Skill Levels","Minion Skill Levels","Spell Skill Levels"},
            "Wands" or "Staves" or "Foci" => new[]{"Spell Skill Levels","Spell Damage %","Cast Speed %","Spell Critical Chance %"},
            "Rings" => new[]{"Added Physical Minimum (attack)","Added Physical Maximum (attack)","Fire Damage %","Total Elemental Resistance %"},
            "Belts" => new[]{"Charm Slots (mods)","Maximum Life","Total Resistance incl. Chaos %"},
            "Body Armours" => new[]{"Spirit","Armour","Evasion","Energy Shield"},
            "Mana Flasks" or "Life Flasks" or "Charms" => new[]{"Flask Duration %","Life Recovery (flask mod)","Mana Recovery (flask mod)"},
            "Traps" => new[]{"Trap Skill Levels","Trap Damage %"},
            _=>Array.Empty<string>()
        };
        bool weapon=Array.IndexOf(Types,type) is >=9 and <=26;
        return top.Concat(weapon?Extra.Skip(3):Array.Empty<string>()).Concat(NamesForAll()).Concat(Extra.Take(3));
    }
    static IEnumerable<string> NamesForAll()=>Boots.Names.Concat(Fields.Keys);
    public static void Fill(Dictionary<string,int> v, Dictionary<string,int> raw){
        foreach(var pair in Fields)v[pair.Key]=pair.Value.Split(' ').Sum(k=>raw.GetValueOrDefault(k));
        v[Extra[0]]=v[Boots.Names[3]]+v[Boots.Names[7]];
        v[Extra[1]]=v["Strength"]+v["Dexterity"]+v["Intelligence"];
        foreach(var pair in raw)v["Raw / "+pair.Key]=pair.Value;
    }
}
