using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;


namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string RetrofitInventory()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var player=LivePlayer();
            var bag=(IList)M(T("dcw"),"z2").Invoke(M(T("efk"),"m").Invoke(player,null),null);
            var wanted=new HashSet<string>(File.ReadAllLines(Path.Combine(testGameData,"retrofit-ids.txt")));
            var rows=new List<object>();
            foreach(var weapon in bag.Cast<object>())
            {
                string id=T("coh").GetProperty("Id").GetValue(weapon,null).ToString();
                if(!wanted.Contains(id))continue;
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                var props=M(T("bk3"),"a7").Invoke(def,null);
                var parts=(IList)props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"});
                var custom=T("coh").GetProperty("CustomProperties").GetValue(weapon,null);
                rows.Add(new{id,name=M(T("bk3"),"az").Invoke(def,null),visual=M(T("bk3"),"a3").Invoke(def,null),stats=string.Join("|",new[]{"ab","ai","y","aj","v","f"}.Select(n=>M(T("bke"),n).Invoke(def,null).ToString()))+"|"+string.Join(",",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString())),
                    condition=(double)T("coh").GetProperty("Durability").GetValue(weapon,null),max=T("coh").GetProperty("MaxDurability").GetValue(weapon,null),
                    loaded=((IList)T("cd1").GetProperty("LoadedAmmo").GetValue(weapon,null)).Cast<object>().Select(x=>x.ToString()).ToArray(),
                    marker=custom.GetType().GetProperty("Item").GetValue(custom,new object[]{"ube.retrofit"}),
                    components=parts.Cast<object>().Select(x=>new{name=M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(x,null),null),quality=T("fv").GetProperty("QualityLevel").GetValue(x,null),id=T("coh").GetProperty("Id").GetValue(x,null).ToString()}).ToArray()});
            }
            if(rows.Count!=wanted.Count)throw new InvalidOperationException("Missing test weapons: "+rows.Count+"/"+wanted.Count);
            return Json(new{ok=true,suite="retrofit-inventory",results=rows});
        }

        private static object auditWindow,auditRoot,auditSettings,auditOriginalSize;
        private static string RetrofitVisual(string command)
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            CloseAudit();
            var player=LivePlayer();var inventory=M(T("efk"),"m").Invoke(player,null);
            var bag=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            var ids=new HashSet<string>(File.ReadAllLines(Path.Combine(testGameData,"retrofit-ids.txt")));
            string Name(object w)=>(string)M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(w,null),null);
            var gun=bag.Cast<object>().First(x=>ids.Contains(T("coh").GetProperty("Id").GetValue(x,null).ToString())&&Name(x).Contains("Hawker")&&!Name(x).Contains("Rapid"));
            M(T("dcw"),"z5",T("coh")).Invoke(inventory,new[]{gun});
            M(T("dcw"),"z4",typeof(int),T("coh")).Invoke(inventory,new[]{(object)0,gun});
            var part=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a").Invoke(null,new object[]{"Weapons\\RapidReloader"});
            M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{part,(object)false});
            var settings=M(T("cnk"),"aq1").Invoke(SuperService("cnk"),null);
            auditSettings=M(T("ls"),"b").Invoke(settings,null);
            var sizeType=T("TimelapseVertigo.Common.Settings.UiSize");
            auditOriginalSize=M(T("a6t"),"m").Invoke(auditSettings,null);
            auditScale=command.Substring("retrofit-visual-".Length);
            bool demo=auditScale=="demo";bool rendered=auditScale=="current"||demo;
            if(rendered)auditScale=M(T("a6t"),"e").Invoke(auditSettings,null).ToString().ToLowerInvariant();
            if(!demo)M(T("a6t"),"b",sizeType).Invoke(auditSettings,new[]{Enum.Parse(sizeType,auditScale,true)});
            try{
                auditRoot=M(T("bcm"),"aau").Invoke(SuperService("bcm"),null);
                auditWindow=M(T("ci3"),"b",T("efk")).Invoke(auditRoot,new[]{player});
                M(T("euz"),"o",typeof(bool)).Invoke(auditWindow,new object[]{true});
                var grid=T("evh").GetField("a",flags).GetValue(auditWindow);
                var pointType=game.ResolveMethod(0x0600BF1F).GetParameters()[3].ParameterType;
                var point=Activator.CreateInstance(pointType,250,150);
                M(T("euz"),"g",pointType).Invoke(auditWindow,new[]{point});

                object[] Children(object x)=>((IEnumerable)M(T("euz"),"al").Invoke(x,null)).Cast<object>().ToArray();
                IEnumerable<object> Desc(object x){foreach(var c in Children(x)){yield return c;foreach(var d in Desc(c))yield return d;}}
                var slot=Desc(grid).FirstOrDefault(x=>T("dkk").IsInstanceOfType(x)&&ReferenceEquals(M(T("cqy"),"x6").Invoke(x,null),gun));
                bool actualSlot=slot!=null;
                if(slot==null){if(rendered)throw new InvalidOperationException("Actual visible inventory slot not found.");slot=Activator.CreateInstance(T("dkk"),new[]{grid,(object)bag.IndexOf(gun)});}
                var e=Activator.CreateInstance(T("b25"),new[]{point,Enum.ToObject(T("eoo"),3)});
                game.ResolveMethod(0x0600250F).Invoke(auditWindow,new[]{slot,e});
                var menu=Children(auditRoot).Single(x=>x.GetType()==T("bys"));
                M(T("ao4"),"a").Invoke(menu,null);
                var bounds=Children(menu).Select(x=>{
                    var p=M(T("euz"),"ah").Invoke(x,null);var sz=M(T("euz"),"a3").Invoke(x,null);
                    return new{type=x.GetType().Name,x=(int)pointType.GetField("X").GetValue(p),y=(int)pointType.GetField("Y").GetValue(p),width=(int)sz.GetType().GetField("c").GetValue(sz),height=(int)sz.GetType().GetField("d").GetValue(sz)};
                }).ToArray();
                if(!bounds.Any(b=>b.type=="dkh"))throw new InvalidOperationException("No attachment icons.");
                for(int a=0;a<bounds.Length;a++)for(int b=a+1;b<bounds.Length;b++){var u=bounds[a];var v=bounds[b];if(u.x<v.x+v.width&&u.x+u.width>v.x&&u.y<v.y+v.height&&u.y+u.height>v.y)throw new InvalidOperationException("Overlap "+auditScale+" "+Json(bounds));}
                if(demo){
                    M(T("euz"),"o",typeof(bool)).Invoke(menu,new object[]{true});
                    var pos=M(T("euz"),"at").Invoke(slot,null);var sz=M(T("euz"),"a3").Invoke(slot,null);
                    return Json(new{ok=true,scale=auditScale,bounds,slotX=(int)pointType.GetField("X").GetValue(pos)+(int)sz.GetType().GetField("c").GetValue(sz)/2,slotY=(int)pointType.GetField("Y").GetValue(pos)+(int)sz.GetType().GetField("d").GetValue(sz)/2,windowVisible=M(T("euz"),"a4").Invoke(auditWindow,null),menuVisible=M(T("euz"),"a4").Invoke(menu,null),rootVisible=M(T("euz"),"a4").Invoke(auditRoot,null)});
                }
                CloseAudit();
                return Json(new{ok=true,scale=auditScale,bounds,actualInventorySlot=actualSlot});
            }catch{CloseAudit();throw;}
        }
        private static string auditScale;
        private static void CloseAudit()
        {
            if(auditRoot!=null){
                var children=((IEnumerable)M(T("euz"),"al").Invoke(auditRoot,null)).Cast<object>().ToArray();
                foreach(var child in children.Where(x=>x.GetType()==T("bys")||ReferenceEquals(x,auditWindow)))M(T("euz"),"g",T("euz")).Invoke(auditRoot,new[]{child});
            }
            if(auditSettings!=null)M(T("a6t"),"b",T("TimelapseVertigo.Common.Settings.UiSize")).Invoke(auditSettings,new[]{auditOriginalSize});
            auditWindow=auditRoot=auditSettings=auditOriginalSize=null;
        }
        private static string RetrofitUi()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var player=LivePlayer();
            var inventory=M(T("efk"),"m").Invoke(player,null);
            var bag=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            var ids=new HashSet<string>(File.ReadAllLines(Path.Combine(testGameData,"retrofit-ids.txt")));
            var def=T("coh").GetProperty("Definition");
            string Name(object w)=>(string)M(T("bk3"),"az").Invoke(def.GetValue(w,null),null);
            var gun=bag.Cast<object>().First(x=>ids.Contains(T("coh").GetProperty("Id").GetValue(x,null).ToString())&&Name(x).Contains("Hawker"));
            var part=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a").Invoke(null,new object[]{"Weapons\\RapidReloader"});
            M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{part,(object)false});
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var ui=SuperService("bcm");
            var root=M(T("bcm"),"aau").Invoke(ui,null);
            if(root==null)throw new InvalidOperationException("Native UI unavailable.");
            var window=Activator.CreateInstance(T("evh"),new[]{player});
            var grid=T("evh").GetField("a",flags).GetValue(window);
            var slot=Activator.CreateInstance(T("dkk"),new[]{grid,(object)bag.IndexOf(gun)});
            if(!ReferenceEquals(M(T("cqy"),"x6").Invoke(slot,null),gun))throw new InvalidOperationException("Native inventory slot did not resolve the test weapon.");
            var pointType=game.ResolveMethod(0x0600BF1F).GetParameters()[3].ParameterType;
            var point=Activator.CreateInstance(pointType,500,350);
            var eventType=T("b25");var mouse=T("eoo");
            object Click(int b)=>Activator.CreateInstance(eventType,new[]{point,Enum.ToObject(mouse,b)});
            object[] Children(object control)=>((IEnumerable)M(T("euz"),"al").Invoke(control,null)).Cast<object>().ToArray();
            M(T("euz"),"g",pointType).Invoke(window,new[]{Activator.CreateInstance(pointType,200,150)});
            M(T("euz"),"aox",T("euz")).Invoke(root,new[]{window});
            var tooltip=game.ResolveMethod(0x0600012F);
            string Text(object control){var tip=tooltip.Invoke(control,new[]{control});return tip==null?"":(string)M(T("ecs"),"a").Invoke(tip,null);}
            try{
                string hint=Text(slot);
                if(!hint.Contains("Right-click to install"))throw new InvalidOperationException("Missing inventory hint: "+hint);
                var before=new HashSet<object>(Children(root));
                game.ResolveMethod(0x0600250F).Invoke(window,new[]{slot,Click(3)});
                var menu=Children(root).SingleOrDefault(x=>x.GetType()==T("bys")&&!before.Contains(x));
                if(menu==null)throw new InvalidOperationException("Right-click did not open native radial.");
                M(T("ao4"),"a").Invoke(menu,null);
                var children=Children(menu);
                var icons=children.Where(x=>x.GetType()==T("dkh")).ToArray();
                if(icons.Length==0)throw new InvalidOperationException("Native attachment choices missing.");
                var selected=icons.FirstOrDefault(x=>Name(M(T("cqy"),"x6").Invoke(x,null)).Contains("Rapid Reloader"));
                int page=0;
                while(selected==null&&page++<12){
                    var more=children.SingleOrDefault(x=>x.GetType()==T("eqw")&&Equals(M(T("euz"),"ai").Invoke(x,null),">>"));
                    if(more==null)throw new InvalidOperationException("Rapid reloader not on radial.");
                    M(T("euz"),"c",eventType).Invoke(more,new[]{Click(1)});
                    menu=Children(root).SingleOrDefault(x=>x.GetType()==T("bys")&&!ReferenceEquals(x,menu));
                    if(menu==null)throw new InvalidOperationException("More did not open another native radial page.");
                    M(T("ao4"),"a").Invoke(menu,null);
                    children=Children(menu);
                    icons=children.Where(x=>x.GetType()==T("dkh")).ToArray();
                    selected=icons.FirstOrDefault(x=>Name(M(T("cqy"),"x6").Invoke(x,null)).Contains("Rapid Reloader"));
                }
                if(selected==null)throw new InvalidOperationException("Rapid reloader not found after cycling pages.");
                string description=Text(selected);
                if(!description.Contains("Left-click to install"))throw new InvalidOperationException("Native attachment tooltip missing: "+description);
                var bounds=children.Select(x=>{
                    var pos=M(T("euz"),"ah").Invoke(x,null);var size=M(T("euz"),"a3").Invoke(x,null);
                    return new{type=x.GetType().Name,x=(int)pointType.GetField("X").GetValue(pos),y=(int)pointType.GetField("Y").GetValue(pos),width=(int)size.GetType().GetField("c").GetValue(size),height=(int)size.GetType().GetField("d").GetValue(size)};
                }).ToArray();
                if(bounds.Any(b=>b.width<=0||b.height<=0))throw new InvalidOperationException("Empty native control.");
                for(int a=0;a<bounds.Length;a++)for(int b=a+1;b<bounds.Length;b++){var u=bounds[a];var v=bounds[b];if(u.x<v.x+v.width&&u.x+u.width>v.x&&u.y<v.y+v.height&&u.y+u.height>v.y)throw new InvalidOperationException("Overlapping radial choices: "+Json(bounds));}
                var chosen=M(T("cqy"),"x6").Invoke(selected,null);
                int count=(int)T("coh").GetProperty("Stacks").GetValue(chosen,null);
                M(T("euz"),"c",eventType).Invoke(selected,new[]{Click(1)});
                if(count==1?bag.Contains(chosen):((int)T("coh").GetProperty("Stacks").GetValue(chosen,null)!=count-1))throw new InvalidOperationException("Native click did not consume one attachment.");
                if(!Name(gun).Contains("Rapid"))throw new InvalidOperationException("Native click did not retrofit weapon.");
                return Json(new{ok=true,suite="retrofit-ui",weapon=Name(gun),hint,description,controls=bounds,nativeClick=true});
            }finally{
                foreach(var menu in Children(root).Where(x=>x.GetType()==T("bys")).ToArray())M(T("euz"),"g",T("euz")).Invoke(root,new[]{menu});
                M(T("euz"),"g",T("euz")).Invoke(root,new[]{window});
            }
        }
    }
}
