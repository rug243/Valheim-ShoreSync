using ShoreSync;
using Key = (int x,int z);

internal static class CoverageChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var store = new TerrainStore<Key>((k,x,z)=>(k.x+x,k.z+z));
        var full = Coverage.Scores(511);
        var edge = Coverage.Scores(0);
        var updates = new Dictionary<Key,float[]>();
        void Publish(Key k,float[] v) { if(v==null) updates.Remove(k); else updates[k]=v; }
        void Submit(Key k,float value,byte[] scores) =>
            store.Merge(k,Enumerable.Repeat(value,1089).ToArray(),scores,Publish);
        check(full.All(q=>q==Coverage.Full),"full coverage");
        check(edge[544]==Coverage.Full && edge[0]<edge[34],"distance to unloaded edge");
        // Adding a neighbouring tile cannot lower any sample's rank.
        for (int mask=0;mask<512;mask++) {
            if ((mask&16)!=0) continue;
            var s=Coverage.Scores(mask);
            for (int bit=1;bit<512;bit*=2) {
                if (bit==16 || (mask&bit)!=0) continue;
                var more=Coverage.Scores(mask|bit);
                check(Enumerable.Range(0,1089).All(i=>s[i]>0 && s[i]<=more[i]),"monotonic support");
            }
        }
        Submit((0,0),12,full);
        var snapshot=updates[(0,0)];
        Submit((0,0),0,edge);
        check(updates[(0,0)][0]==12 && updates[(0,0)][544]==0,"partial loss and local edit");
        Submit((0,0),-5,full);
        check(updates[(0,0)].All(v=>v==-5) && snapshot.All(v=>v==12),"lower and immutable");
        Submit((0,0),3,full);
        check(updates[(0,0)][0]==3,"raise");
        Submit((0,0),0,full);
        check(store.Values.Count==0 && store.Quality.Count==0 && updates.Count==0,"remove");
        Submit((-1,-1),2,edge); Submit((0,-1),3,edge); Submit((-1,0),4,edge); Submit((0,0),5,edge);
        Submit((-1,-1),7,full);
        check(updates[(0,0)][0]==7 && updates[(0,-1)][1056]==7 && updates[(-1,0)][32]==7,"corner");
        Submit((-1,-1),0,full);
        check(!updates.ContainsKey((-1,-1)) && updates[(0,0)][0]==0,"clear corner");
        store.Clear(); updates.Clear();
        var legacy=Enumerable.Repeat(2f,1089).ToArray();
        store.Merge((2,2),legacy,new byte[1089],Publish,true);
        Submit((2,2),3,edge);
        check(updates[(2,2)][0]==3,"upgrade unranked");
        Submit((2,2),12,full);
        using var f=new MemoryStream();
        WorldCache.Write(f,store.Values,k=>k.x,k=>k.z,store.Quality);
        store.Clear();updates.Clear();f.Position=0;
        WorldCache.Read(f,(x,z,v,q)=>store.Merge((x,z),v,q,Publish,true));
        Submit((2,2),0,edge);
        check(updates[(2,2)][0]==12,"restart preserves coverage");
        store.Clear();
        check(store.Values.Count+store.Quality.Count==0,"world change");
    }
}
