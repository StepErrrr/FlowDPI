using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static System.Math;
namespace Flow;

enum Pulse { Rest, Gather, Assemble, Link, Live, Return, Warning }

// Static geometry lives in frozen drawings. WPF animates the layer transforms.
sealed class LivingCore : Grid
{
    readonly TranslateTransform drift = new();
    readonly RotateTransform flow = new();
    readonly Image streams;
    readonly bool motion;
    static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString("#"+hex);
    static SolidColorBrush Ink(string hex) => new(ColorOf(hex));
    static RadialGradientBrush Radial(params (double at,string hex)[] stops)
    {
        var b=new RadialGradientBrush();
        foreach(var (at,hex) in stops)b.GradientStops.Add(new(ColorOf(hex),at));
        return b;
    }
    static Point Orbit(double a,double r,double squash=1,double tilt=0)
    {
        double x=r*Cos(a),y=r*Sin(a)*squash;
        return new(x*Cos(tilt)-y*Sin(tilt),y*Cos(tilt)+x*Sin(tilt));
    }
    static void Curve(DrawingContext dc,Pen pen,int n,Func<int,Point> sample)
    {
        var path=new StreamGeometry();
        using(var g=path.Open()){
            g.BeginFigure(sample(0),false,false);
            for(int i=1;i<=n;i++)g.LineTo(sample(i),true,true);
        }
        dc.DrawGeometry(null,pen,path);
    }
    Image Layer(int radius,Action<DrawingContext> paint,Transform? transform=null)
    {
        int h=Min(radius,170);
        var group=new DrawingGroup();
        using(var d=group.Open()){
            d.DrawRectangle(Brushes.Transparent,null,new Rect(-radius,-h,2*radius,2*h));
            paint(d);
        }
        group.Freeze();
        var img=new Image{Source=new DrawingImage(group),Width=2*radius,Height=2*h,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            RenderTransformOrigin=new(.5,.5),RenderTransform=transform??Transform.Identity};
        if(motion)img.CacheMode=new BitmapCache(1.3);
        Children.Add(img);return img;
    }
    readonly int fps;
    DoubleAnimation Loop(double a,double b,double sec,bool back=false){
        var animation=new DoubleAnimation(a,b,TimeSpan.FromSeconds(sec)){AutoReverse=back,RepeatBehavior=RepeatBehavior.Forever};
        Timeline.SetDesiredFrameRate(animation,fps);return animation;
    }
    public LivingCore(Pulse state,bool night,int intensity)
    {
        Height=320;ClipToBounds=true;
        motion=intensity>0;
        fps=intensity<2?20:state==Pulse.Rest?30:60;
        bool warning=state==Pulse.Warning,live=state==Pulse.Live,fast=state==Pulse.Link;
        var ice=warning?"FF9969":night?"5AF7FF":"007FAB";
        var violet=warning?"FF487D":night?"9984FF":"6357EC";
        var rng=new Random(31);
        var sky=Layer(492,d=>{
            var glow=Radial((0,"866040EF"),(.55,"232668D5"),(1,"00123765"));
            d.DrawEllipse(glow,null,new(32,12),409,169);
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<36;i++){
                double step=rng.NextDouble();
                Curve(d,new Pen(Ink((night?"19":"17")+(side<0?ice:violet)),.72),100,j=>{
                    double x=110+3.75*j;
                    return new(side*x,Sin(x/78+step*1.6)*x*.19+(step-.5)*68+30);
                });
            }
            for(int i=0;i<220;i++){
                Point pt=new(rng.Next(-485,485),rng.Next(-159,159));
                double r=i%9==0?1.5:.65;
                d.DrawEllipse(Ink((i%5==0?"A0":"51")+ice),null,pt,r,r);
            }
        },drift);
        if(motion){
            drift.BeginAnimation(TranslateTransform.YProperty,Loop(-4,4,7,true));
        }
        if(intensity==2)MouseMove+=(_,e)=>{
            var p=e.GetPosition(this); drift.X=(p.X-ActualWidth/2)*.018;
        };
        var bloom=Layer(160,d=>{
            d.DrawEllipse(Radial((0,"00112150"),(.5,"652071EC"),(.61,"7652DDFF"),(1,"00011844")),null,new(),159,159);
            for(int i=0;i<120;i++){
                double a=i*PI/60;
                d.DrawLine(new Pen(Ink((i%5==0?"B5":"55")+ice),1),Orbit(a,143),Orbit(a,i%5==0?150:146));
            }
        });
        if(motion)bloom.BeginAnimation(OpacityProperty,Loop(live?.72:.38,1,warning?.85:3.4,true));
        void Ring(DrawingContext d,double tilt,bool front,string color){
            double angle=front?0:PI;
            foreach(double stroke in new[]{7d,2.4,.85})
                Curve(d,new Pen(Ink((stroke>3?"16":stroke>1?"45":"EE")+color),stroke),120,
                    j=>Orbit(angle+PI*j/120,151,.37,tilt));
            var pos=Orbit(angle+.38,151,.37,tilt);
            d.DrawEllipse(Radial((0,color),(1,"00"+color)),null,pos,10,10);
            d.DrawEllipse(Brushes.White,null,pos,2,2);
        }
        var spin=new RotateTransform();
        void Belts(bool front){
            var band=Layer(160,d=>{Ring(d,-.39,front,ice);Ring(d,.59,front,violet);},spin);
            if(motion&&state==Pulse.Assemble)band.BeginAnimation(OpacityProperty,Loop(.18,1,1.1,true));
        }
        Belts(false);
        var body=new ScaleTransform();
        Layer(110,d=>{
            var sea=Radial((0,"040C22"),(.57,"06142E"),(.84,"0C4175"),(.97,"16ADD4"),(1,"AEFEFF"));
            d.DrawEllipse(sea,new Pen(Ink(ice),1.4),new(),99,99);
            d.DrawEllipse(Radial((0,"A1653BEE"),(1,"003A1B9A")),null,new(44,40),54,55);
            // Project a warped latitude mesh onto the visible hemisphere.
            for(int k=-27;k<=27;k++){
                double lat=k*PI/56;
                Point Project(double a){
                    double x=Sin(a)*Cos(lat),y=Sin(lat),z=Cos(a)*Cos(lat);
                    double t=.66*x-.45+.11*Sin(lat*5);
                    return new(98*(x*Cos(t)-y*Sin(t)),98*(x*Sin(t)+y*Cos(t)) + 6*z*Sin(x*6));
                }
                Curve(d,new Pen(Ink(k<0?"6656F9FF":"808594FF"),.6),90,j=>Project((j-45)*PI/90));
                for(int j=-32;j<=32;j++){
                    var point=Project(PI*j/64);
                    double r=rng.NextDouble()*.92;
                    d.DrawEllipse(k<0?Brushes.Aqua:Brushes.LightSkyBlue,null,point,r,r);
                }
            }
            d.DrawEllipse(Radial((0,"FF031028"),(.52,"F004112C"),(1,"00071431")),null,new(),74,74);
            var logo=new Pen(Brushes.White,4.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            foreach(int offset in new[]{-6,6})
                Curve(d,logo,60,j=>new((j-30)*.83,offset+5*Sin((j-30)*.115)));
        },body);
        if(motion){
            double low=state is Pulse.Gather or Pulse.Assemble?.83:live?.99:.959;
            body.BeginAnimation(ScaleTransform.ScaleXProperty,Loop(low,1,fast?1:3.4,true));
            body.BeginAnimation(ScaleTransform.ScaleYProperty,Loop(low,1,fast?1:3.4,true));
            spin.BeginAnimation(RotateTransform.AngleProperty,Loop(0,360,fast?4:live?38:state==Pulse.Rest?110:14));
        }
        Belts(true);
        var converge=new ScaleTransform();
        var transform=new TransformGroup();transform.Children.Add(flow);transform.Children.Add(converge);
        streams=Layer(160,d=>{
            for(int i=0;i<64;i++){
                double a=rng.NextDouble()*2*PI,r=rng.Next(104,150);
                d.DrawLine(new Pen(Ink("8854EFFF"),1),Orbit(a,r),Orbit(a+.065,r));
                d.DrawEllipse(Ink(ice),null,Orbit(a+.065,r),1.2,1.2);
            }
        },transform);
        if(state is Pulse.Gather or Pulse.Return){
            if(motion){
                converge.BeginAnimation(ScaleTransform.ScaleXProperty,Loop(1,.17,1.45));
                converge.BeginAnimation(ScaleTransform.ScaleYProperty,Loop(1,.17,1.45));
            }
        }else{
            streams.Opacity=0;
            
        }
        gathering=state is Pulse.Gather or Pulse.Return;
    }
    readonly bool gathering;
    public void Rate(double bytes){
        if(gathering||!motion)return;
        if(bytes>0&&streams.Opacity==0)flow.BeginAnimation(RotateTransform.AngleProperty,Loop(0,360,8));
        if(bytes==0&&streams.Opacity>0)flow.BeginAnimation(RotateTransform.AngleProperty,null);
        streams.Opacity=bytes>0?Min(1,Log10(1+bytes)/7):0;
    }
}
