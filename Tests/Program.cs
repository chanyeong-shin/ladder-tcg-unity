using System;
using System.Linq;
using Breach;
class Program {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
 static Battle Empty(){var b=new Battle(7,0);b.Hands[0].Clear();b.Hands[1].Clear();return b;}
 static int Main(){try {Run();return 0;}catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}}
 static void Run(){
 var b=Empty();b.Hands[0].Add(Card.Inject);b.SaveAction();Check(b.Play(0,0,1),"inject accepted");Check(b.Power[0,1]==1&&b.Hands[0].Count==0,"use consumes card");b.Undo();Check(b.Power[0,1]==0&&b.Hands[0][0]==Card.Inject,"undo restores state");
 b=Empty();b.Hands[0].Add(Card.Reroute);Check(b.Play(0,0,0),"build rung");b.Hands[0].Add(Card.Reroute);Check(!b.Play(0,0,1),"adjacent same row forbidden");Check(b.Play(0,0,0)&&b.Rungs[0]==-1,"remove existing rung");
 b=Empty();b.Power[0,0]=2;b.Power[1,0]=1;var report=b.Resolve();Check(b.Health[1,0]==0&&b.Health[0,0]==1,"cancellation then hit");Check(b.Power[0,0]==0,"clear ammunition");
 b=Empty();b.Hands[0].Add(Card.ZeroDay);b.Power[0,0]=1;b.Power[1,0]=4;Check(b.Play(0,0,Battle.ZeroDayTarget(0,0,0))&&b.Power[0,0]==1&&b.Hidden.Count==1,"Zero-Day adds no attack strength");var zeroReport=b.Resolve();Check(b.Health[0,0]==1&&b.Health[1,0]==1&&zeroReport.Packets.All(p=>p.Power==0),"own-channel Zero-Day cancels colliding attacks regardless of strength");
 b=Empty();b.Power[0,1]=2;b.Power[1,1]=4;b.Hidden.Add(new Secret(0,Card.ZeroDay,Battle.ZeroDayTarget(0,1,1)));zeroReport=b.Resolve();Check(zeroReport.Packets.All(p=>p.Power==0)&&b.Health[0,1]==1&&b.Health[1,1]==1,"Zero-Day can target the opponent channel directly");
 b=Empty();b.Power[0,0]=2;b.Hidden.Add(new Secret(0,Card.ZeroDay,Battle.ZeroDayTarget(0,0,0)));b.Resolve();Check(b.Health[1,0]==0,"unopposed Zero-Day-marked attack keeps its original strength");
 b=Empty();for(int i=0;i<3;i++)b.Health[0,i]=b.Health[1,i]=3;b.Power[0,1]=2;b.Power[1,1]=4;b.Hidden.Add(new Secret(0,Card.ZeroDay,1));b.Hidden.Add(new Secret(1,Card.Firewall,1));b.Resolve();Check(b.Health[0,1]==3&&b.Health[1,1]==3,"firewall blocks attacks before Zero-Day collision");
 b=Empty();for(int i=0;i<3;i++)b.Health[0,i]=b.Health[1,i]=3;b.Power[0,0]=1;b.Power[1,0]=2;b.Hidden.Add(new Secret(0,Card.ZeroDay,0));b.Hidden.Add(new Secret(1,Card.ZeroDay,0));zeroReport=b.Resolve();Check(zeroReport.Packets.All(p=>p.Power==0)&&b.Health[0,0]==3&&b.Health[1,0]==3,"both Zero-Day effects still cancel both attacks");
 b=Empty();b.Hands[0].Add(Card.Firewall);b.Play(0,0,0);b.Power[0,0]=3;b.Power[1,0]=3;b.Resolve();Check(b.Health[0,0]==1&&b.Health[1,0]==1,"firewall blocks both sides");
  b=Empty();for(int i=0;i<3;i++)b.Health[0,i]=b.Health[1,i]=3;b.Rungs[0]=0;b.Rungs[1]=1;b.Power[1,0]=1;Check(b.Route(1,0).End==2&&b.Route(1,0).Cells.Exists(x=>x.Lane==1),"fixture: route 1/0 passes lane 1 and ends at lane 2");b.Hidden.Add(new Secret(0,Card.Firewall,1));b.Resolve();Check(b.Health[0,2]==2,"firewall does not block a packet that only passes its channel");
  b=Empty();for(int i=0;i<3;i++)b.Health[0,i]=b.Health[1,i]=3;b.Rungs[0]=0;b.Rungs[1]=1;b.Power[1,0]=1;b.Hidden.Add(new Secret(0,Card.Firewall,2));b.Resolve();Check(b.Health[0,2]==3,"firewall blocks a packet arriving on its channel");
 b=Empty();b.Power[0,1]=3;b.Resolve();Check(b.Health[1,0]==1&&b.Health[1,1]==0&&b.Health[1,2]==1&&b.Winner==-1,"overkill damage stays on the attacked channel");
 b=Empty();Array.Clear(b.Health,0,b.Health.Length);b.Resolve();Check(b.Winner==-2,"both sides destroyed is draw");
 b=Empty();b.Health[0,0]=0;b.Hands[0].Add(Card.Inject);Check(!b.Play(0,0,0),"offline source rejects attack");
 b=Empty();b.Hands[0].Add(Card.Reroute);b.Hands[0].Add(Card.Buffer);b.SaveAction();b.Play(0,1,0);Check(b.Hands[0].Count==2,"buffer draws one card");int drawn=b.Hands[0].Count-1;Check(!b.IsBufferInjectLocked(0,0)&&b.IsBufferInjectLocked(0,drawn),"only Buffer-drawn card is locked from Inject conversion");Check(!b.CanPlay(0,drawn,0,true)&&b.CanPlay(0,0,0,true),"Buffer lock blocks conversion while existing card can convert");string draw=string.Join(",",b.Hands[0]);Check(!b.Undo()&&draw==string.Join(",",b.Hands[0]),"Buffer draw keeps existing non-undoable behavior");b.EndAction();Check(!b.IsBufferInjectLocked(0,drawn),"Buffer conversion lock expires after the action turn");b.Draw(0,20);Check(b.Hands[0].Count==5,"hand limit five");
 b=Empty();b.Hands[0].Add(Card.Inject);b.Hands[0].Add(Card.Reroute);b.Hands[0].Add(Card.Inject);b.SaveAction();b.Play(0,0,0);b.Play(0,0,0);b.Play(0,0,2);
 Check(b.UndoSteps==3&&b.Undo()&&b.Power[0,2]==0&&b.Rungs[0]==0&&b.Power[0,0]==1&&b.Hands[0].Count==1,"undo reverts only the last action");
 Check(b.Undo()&&b.Rungs[0]==-1&&b.Power[0,0]==1&&b.Hands[0].Count==2,"second undo reverts the previous action");
 Check(b.Undo()&&b.Power[0,0]==0&&b.Hands[0].Count==3&&!b.Undo(),"undo stops at turn start");
 b=Empty();b.Hands[0].Add(Card.Inject);b.Hands[0].Add(Card.Buffer);b.SaveAction();b.Play(0,0,0);b.Play(0,0,0);b.Hands[0].Clear();b.Hands[0].Add(Card.Inject);b.Play(0,0,1);
 Check(b.Undo()&&b.Power[0,1]==0&&!b.Undo()&&b.Power[0,0]==1,"draw locks every earlier action");
 b=Empty();b.Hands[0].Add(Card.Inject);b.SaveAction();b.Play(0,0,0);b.EndAction();Check(!b.Undo()&&b.Power[0,0]==1,"ending the action clears undo");
 b=Empty();b.Power[0,1]=2;b.EndAction();Check(b.Actor==1&&b.Phase==1,"defender gets turn");b.Hands[1].Add(Card.Inject);b.SaveAction();b.Play(1,0,2);b.Undo();Check(b.Power[0,1]==2&&b.Power[1,2]==0,"defender undo preserves attacker");
 b=Empty();b.EndAction();b.EndAction();Check(b.Phase==2,"resolution phase");b.Resolve();b.NextRound();Check(b.Round==2&&b.Attacker==1&&b.Actor==1,"alternate attacker");
 b=Empty();b.Rungs[0]=0;b.Rungs[1]=1;Check(b.Route(0,0).End==1&&b.Route(1,0).End==2,"opposite route traversal");
 b=Empty();b.Power[0,0]=3;b.Power[0,1]=3;b.Resolve();Check(b.Health[1,0]==0&&b.Health[1,1]==0&&b.Health[1,2]==1&&b.Winner==-1,"separate attacks destroy only their target channels");
 b=Empty();b.Power[1,1]=4;var concentrated=b.Resolve();Check(b.Health[0,1]==0&&b.Health[0,0]==1&&b.Health[0,2]==1&&b.Alive(0)==2&&b.Winner==-1&&concentrated.Packets.Single(p=>p.Owner==1).Initial==4,"bot attack strength four destroys one channel without ending the battle");
 b=Empty();b.Hands[0].Add(Card.Buffer);b.Hands[0].Add(Card.Overflow);b.SaveAction();b.Play(0,1,0);Check(b.Hands[0].Count==0&&b.PendingOverflowDraws[0]==2&&b.Hidden.Count==1&&b.NextRoundDrawCount(0)==4,"Overflow discards remaining hand and schedules discarded count plus one");Check(!b.Undo(),"Overflow draw remains non-undoable");b.Resolve();Check(b.Hands[0].Count==0,"Overflow does not draw immediately");b.NextRound();Check(b.Hands[0].Count==4&&b.PendingOverflowDraws[0]==0,"Overflow bonus is combined with the next round draw");
 b=Empty();b.Hands[0].AddRange(new[]{Card.Inject,Card.Reroute,Card.Buffer,Card.ZeroDay,Card.Overflow});b.Play(0,4,0);Check(b.Hands[0].Count==0&&b.PendingOverflowDraws[0]==5&&b.NextRoundDrawCount(0)==7,"Overflow discards all four remaining cards and reserves five bonus draws");b.Phase=2;b.NextRound();Check(b.Hands[0].Count==5,"round draw plus Overflow bonus respects the five-card hand cap");
 b.Hands[0].Clear();b.Hands[1].Clear();b.EndAction();b.EndAction();b.Resolve();b.NextRound();Check(b.Hands[0].Count==2&&b.PendingOverflowDraws[0]==0&&b.NextRoundDrawCount(0)==2,"Overflow bonus is consumed once and does not compound in later rounds");
 b=Empty();b.Phase=2;b.NextRound();Check(b.Hands[0].Count==2&&b.Hands[1].Count==2,"base round draw is two cards per player");
 b=Empty();b.Health[0,0]=0;b.Health[0,1]=0;Check(b.NextRoundDrawCount(0)==2&&b.NextRoundDrawCount(1)==2,"destroyed servers do not change either player's base draw count");b.Phase=2;b.NextRound();Check(b.Hands[0].Count==2&&b.Hands[1].Count==2,"destroyed servers still receive the same two-card base draw");
 b=Empty();b.Hands[1].AddRange(new[]{Card.Inject,Card.Reroute,Card.Inject,Card.Buffer});b.Phase=2;Check(b.NextRoundDrawCount(0)==2&&b.NextRoundDrawCount(1)==2,"both players request two cards even when one hand is nearly full");b.NextRound();Check(b.Hands[0].Count==2&&b.Hands[1].Count==5,"the opponent inserts only one of its two draws when one hand slot remains");
 b=Empty();b.Phase=1;b.Power[0,0]=1;b.Power[1,0]=3;b.Hands[1].Add(Card.Firewall);
 Check(!b.ChooseBot(out var bi,out var bt),"bot does not wall off its winning counterattack");
 b=Empty();b.Attacker=1;b.Health[0,1]=b.Health[0,2]=0;b.Hidden.Add(new Secret(1,Card.ZeroDay,0));b.Hands[1].Add(Card.ZeroDay);
 Check(!b.ChooseBot(out bi,out bt),"bot does not repeat an already lethal reserved zero-day");
 b=Empty();b.Phase=1;b.Power[0,0]=3;b.Hands[1].Add(Card.Firewall);
 Check(b.ChooseBot(out bi,out bt)&&bt==0,"bot blocks an otherwise lethal public attack");
 b=Empty();b.Attacker=1;b.Health[0,0]=0;b.Power[1,0]=1;b.Hands[1].Add(Card.Reroute);
 Check(b.ChooseBot(out bi,out bt)&&bt%2==0,"bot reroutes ammunition toward a live server");
 var plain=Empty();plain.Phase=1;plain.Power[0,1]=2;plain.Hands[1].Add(Card.Inject);plain.Hands[1].Add(Card.Firewall);
 var hidden=Empty();hidden.Phase=1;hidden.Power[0,1]=2;hidden.Hands[1].Add(Card.Inject);hidden.Hands[1].Add(Card.Firewall);hidden.Hands[0].Add(Card.Overflow);hidden.Hands[0].Add(Card.ZeroDay);
 plain.ChooseBot(out var pi,out var pt);hidden.ChooseBot(out var hi,out var ht);
 Check(pi==hi&&pt==ht,"bot decision cannot read opponent hand");
 Check(hidden.Power[0,1]==2&&hidden.Hidden.Count==0&&hidden.Hands[1].Count==2,"bot evaluation leaves live board untouched");
 var seen=Empty();seen.Phase=1;seen.Power[0,1]=1;seen.Hidden.Add(new Secret(0,Card.ZeroDay,Battle.ZeroDayTarget(0,0,1)));seen.Hands[1].Add(Card.Firewall);
 Check(seen.ChooseBot(out var si,out var st)&&st==1,"bot reacts to a public security card (zero-day) with a firewall");
 b=Empty();b.Hands[0].Add(Card.Reroute);Check(b.Play(0,0,Battle.RungTarget(0,Battle.Mine))&&b.RungRiders[0]==0,"blue rung rides placer only");
 Check(b.Route(0,0).End==1&&b.Route(1,0).End==0,"blue rung is ignored by the opponent");
 b=Empty();b.Hands[1].Add(Card.Reroute);b.Phase=1;Check(b.Play(1,0,Battle.RungTarget(4,Battle.Theirs))&&b.RungRiders[2]==0,"red rung rides the placer's opponent");
 Check(b.Route(0,0).End==1&&b.Route(1,0).End==0,"red rung turns only the other side");
 b=Empty();b.Hands[0].Add(Card.Reroute);b.Play(0,0,Battle.RungTarget(0,Battle.Both));Check(b.RungRiders[0]==-1&&b.Route(0,0).End==1&&b.Route(1,0).End==1,"yellow rung rides both");
 b.Hands[0].Add(Card.Reroute);Check(!b.CanPlay(0,0,Battle.RungTarget(0,Battle.Theirs))&&b.Play(0,0,0)&&b.Rungs[0]==-1&&b.RungRiders[0]==-1,"removing a rung is one target and clears its color");
 b=Empty();b.Hands[0].Add(Card.Reroute);b.SaveAction();b.Play(0,0,Battle.RungTarget(2,Battle.Theirs));Check(b.Undo()&&b.RungRiders[1]==-1,"undo restores rung color");
 b=Empty();b.Attacker=1;b.Hands[1].Add(Card.Inject);b.Hands[1].Add(Card.Inject);b.Hands[1].Add(Card.Buffer);
 for(int g=0;g<6&&b.ChooseBot(out bi,out bt);g++)b.Play(1,bi,bt);
 Check(Math.Max(b.Power[1,0],Math.Max(b.Power[1,1],b.Power[1,2]))>=2,"attacking bot stacks injects on one channel");
 // Draw cards may be played multiple times per action turn; Buffer's card-by-card Inject lock remains separate.
 b=Empty();b.Hands[0].Add(Card.Buffer);b.Hands[0].Add(Card.Buffer);b.SaveAction();Check(b.Play(0,0,0)&&b.Play(0,0,0),"multiple Buffer cards can be played in one action turn");
 b=Empty();b.Hands[0].Add(Card.Buffer);b.Hands[0].Add(Card.Overflow);b.SaveAction();Check(b.Play(0,0,0),"Buffer can be played first");int ov=b.Hands[0].IndexOf(Card.Overflow);Check(ov>=0&&b.CanPlay(0,ov,0)&&b.Play(0,ov,0),"Overflow can also be played during the same action turn");Check(!b.Undo(),"draw effects retain non-undoable behavior");
 b=Empty();b.Attacker=1;b.Hands[1].Add(Card.Buffer);b.Hands[1].Add(Card.Buffer);int draws=0;
 for(int g=0;g<6&&b.ChooseBot(out bi,out bt);g++){if(b.Hands[1][bi]==Card.Buffer)draws++;b.Play(1,bi,bt);}
 Check(draws>=2,"bot may play multiple Buffer cards in one action turn");
 Console.WriteLine("TOTAL "+count);
 }
}
