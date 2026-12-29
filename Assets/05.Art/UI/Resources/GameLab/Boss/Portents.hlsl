// Only the bounding area is rasterized. Integrate from the front of the moving
// ellipsoid to the first solid object (body, leaf or terrain) along each ray.
half4 ForestVeil(float3 start, float2 pixel, float release)
{
    float3 ray = -normalize(GetWorldSpaceViewDir(start));
    float3 radii = float3(3.54,2.34,3.54) + float3(.75,.29,.75)*release;
    float3 relative = (start - _Canopy.xyz) / radii;
    float3 dir = ray / radii;
    float a = dot(dir,dir);
    float b = dot(relative,dir);
    float discriminant = b*b - a*(dot(relative,relative)-1);
    clip(discriminant);
    float h = sqrt(max(0,discriminant));
    float front = max(0,(-b-h)/a);
    float back = (-b+h)/a;
    [branch] if (_CameraDepthTexture_TexelSize.z > 2)
    {
        float z = SampleSceneDepth(GetNormalizedScreenSpaceUV(pixel));
        float depth = unity_OrthoParams.w > .5 ? LinearDepthToEyeDepth(z) : LinearEyeDepth(z,_ZBufferParams);
        float extent = (depth + TransformWorldToView(start).z) / max(.1,-TransformWorldToViewDir(ray).z);
        back = min(back,extent);
    }
    clip(back - front - .001);
    float stride = (back-front)/9;
    float3 at = relative + dir*(front + .5*stride);
    float t = _Seconds*.49;
    float transmittance = 1;
    float3 scatter = 0;
    [loop] for (int i=0;i<9;i++,at+=dir*stride)
    {
        // Opposing eddies at the feet and shoulders open outwards as guard is raised.
        float radius = length(at.xz);
        float roll = 1.38*at.y + 2.34*radius + t + release*1.65;
        float2 curl = float2(cos(roll),sin(roll));
        float2 p = at.xz + curl*(.13 + .26*radius);
        float drift = noise(p*2.88 + float2(t*.34,at.y*2.18));
        float wisp = noise((at.zy+at.xy*.41)*4.91 + float2(t,-t)*.8 + drift*2.62);
        float grit = noise(p*10.7 + float2(at.y*3.37,-t) + wisp*2.74);
        float cloud = drift*.39 + wisp*.39 + grit*.22;
        float rimNoise = .16*(grit-.56) + .24*(drift-.51);
        float edge = smoothstep(.014,.73,1-dot(at,at)+rimNoise);
        float opening = smoothstep(-.16,.15,radius - release*1.42 + .28*cloud + .17*curl.y);
        float ring = saturate(1-abs(.64-radius+.15*(drift-.5))*1.64);
        float stream = at.y + .22*curl.x + .44*(drift-.5) + .16*(grit-.5);
        float fold = 1-smoothstep(.02,.27,abs(stream+.13*wisp));
        float amount = (.034 + .72*smoothstep(.32,.71,cloud) + .17*fold) * opening * edge * (.42+ring*.83);
        float opacity = 1-exp2(-amount*stride*(1-release)*_Canopy.w);
        float light = saturate(.29 + at.y*.45 - at.x*.18 + .56*wisp + .28*grit);
        // Match the moonlit tips to the cool mist in the surrounding forest.
        float3 shade = lerp(float3(.016,.029,.028),float3(.086,.161,.144),light*light);
        float silver = smoothstep(.56,.84,cloud + .16*at.y) * (.32+ring);
        float fringe = (1-smoothstep(.0,.083,abs(stream-.02))) * smoothstep(.34,.74,cloud);
        float wane = smoothstep(.48,.8,grit + .13*cloud);
        float plumeRim = exp2(-abs(stream-.063)*21.8)*ring*wane;
        float dispersal = exp2(-8.7*abs(radius-release*1.22)) * release;
        shade += float3(.122,.219,.208)*(silver+.57*fold*ring*grit+.68*fringe);
        shade += float3(.237,.436,.323)*(plumeRim + dispersal*edge*ring);
        shade += float3(.188,.371,.177)*release*edge*ring;
        scatter += transmittance*opacity*shade;
        transmittance *= 1-opacity;
    }
    return half4(scatter,1-transmittance);
}

// Coordinates in the field mesh are centred on the effect, in [-1,1].
// These layers share the premultiplied field pass so the cuts and the scenery sort together.
half4 Corona(float2 uv, float k, half4 c)
{
    float d = length(uv);
    clip(1-d);
    float2 v = uv / max(d, .0004);
    float t = _Seconds*.37;
    float radius = .515;
    float q = plume(v * 6.17 + float2(t,-t) + 2*d);
    float f = noise(v*19.14 - t*1.18 + q*2) - .45;
    float dust = plume(uv*7 + q + t);
    float glow = abs(d - radius - .016*f);
    float edge = exp2(-145 * glow);
    float shell = exp2(-25 * glow);
    float hot = exp2(-11 * glow);
    float sparks = smoothstep(.21,.78,q + .15*f) * (.5+.5*sin(21*d-t*7+11*q));
    float limb = (1-smoothstep(.51,.52,d))*.96;
    float jets = smoothstep(.495,.55,d) * (1-smoothstep(.54,.97,d + .25*(.44-q)));
    float ash = jets * pow(saturate(.37+f+q*.42),3);
    float2 spin = float2(cos(t),sin(t));
    float spot = pow(saturate(dot(v,spin)),47);
    float3 body = lerp(float3(.004,.002,.021), float3(.045,.006,.069),dust*hot);
    float3 plasma = lerp(float3(.41,.09,1.22),float3(1.98,.29,.043),smoothstep(-.76,.57,v.y+.53*q));
    float3 light = plasma*(shell*.63 + sparks*hot + ash*(.31+.5*q));
    light += float3(2.71,1.63,.64) * (edge*(1.29+.8*f)+spot*hot*.83);
    float a = c.a * saturate(limb + .22*ash + .5*shell);
    return half4(body*limb*c.a + light*c.a,a);
}

half4 AfterRing(float2 uv, float progress, half4 c)
{
    float d = length(uv);
    clip(1-d);
    float2 n = uv/max(d,.001);
    float dust = noise(n*7.64+progress*1.61);
    float curl = noise(n*18.7+progress*.8);
    float r = .19+.66*progress;
    float ramp = d-r + (dust-.47)*(.05+.12*progress) + (curl-.5)*.043;
    float crest = exp2(-abs(ramp)*87) * smoothstep(.37,.71,dust+.22*curl);
    float under = smoothstep(-.36,-.04,ramp)*(1-smoothstep(-.04,.083,ramp));
    float spray = plume(n*16 + d*7 - progress*3.6);
    float a = spray*.29*under*c.a;
    float3 color = c.rgb * (crest*(.33+.38*curl) + under*.33*spray*spray);
    return half4(color*c.a + a*.04,a);
}

half4 Sigil(float2 uv, float k, half4 c)
{
    float r = length(uv);
    clip(1-r);
    float2 dir = uv / max(.001,r);
    float t = _Seconds*.49 + k*7.4;
    float drift = noise(dir*3.27 + t*.42);
    float grain = noise(uv*15 + drift + k);
    float ph = atan2(dir.y,dir.x+.00001);
    float thread = r - .766 - .033*(drift-.5);
    float focus = smoothstep(.21,.88,noise(dir*3.19 + k + t*.83));
    float rim = exp2(-abs(thread)*92)*focus;
    float flecks = exp2(-abs(thread+.128)*49) * smoothstep(.63,.84,grain);
    float run = max(0,cos(11*ph + k)) * smoothstep(.5,.75,grain);
    float light = rim*.56 + flecks*.63 + run*.32*smoothstep(.62,.75,r)*(1-smoothstep(.76,.85,r));
    float pad = (1-smoothstep(.13,.93,r))*.47;
    float3 ray = c.rgb * (light + .128*grain*pad);
    return half4(ray*c.a,saturate(.18*light+pad)*c.a);
}

// Following the actual sampled motion gives a curved wake even under a hit stop.
// x is the distance behind the edge, y goes across the ribbon.
half4 Slipstream(float2 uv, float k, half4 c)
{
    float2 flow = float2(uv.x * 5.6 - _Seconds * 4.4, uv.y * 1.37 + k);
    float eddy = noise(flow*.93);
    float fibers = noise(flow*float2(1.7,6.1) + eddy*.83);
    float current = noise(flow*float2(.54,11) + eddy*2);
    float y = uv.y + (eddy-.49)*(.15+.22*uv.x) + (fibers-.5)*.08;
    float edge = exp2(-abs(y)*15);
    float spray = (1 - smoothstep(.07, .92, abs(y))) * (current*.81 + fibers*.44);
    float thread = exp2(-abs(y+.38-.25*eddy)*52)*smoothstep(.24,.7,fibers);
    float fade = c.a * (1-smoothstep(.08,1,uv.x)) * smoothstep(0,.044,uv.x);
    float a = (.14*edge + .17*spray)*fade;
    return half4((c.rgb*(.59*edge + .53*thread + .28*spray) + .37*edge*edge)*fade,saturate(a));
}

// Dust hangs low and dissolves into geometry at contact. Only these small clouds sample depth.
half4 Loam(float2 uv, float k, half4 c, float3 world, float2 pixel)
{
    float r = dot(uv,uv);
    clip(1-r);
    float2 drift = uv*1.28 + float2(k + .23*_Seconds, -.68*_Seconds);
    float turn = noise(drift*1.13);
    float p = plume(drift*2.71 + float2(-uv.y,uv.x)*turn*1.47);
    float fall = saturate(.67 - .84*r + (p-.54)*.78);
    float a = c.a * fall * smoothstep(.23,.69,p);
    [branch] if (_CameraDepthTexture_TexelSize.z > 2)
    {
        float z = SampleSceneDepth(GetNormalizedScreenSpaceUV(pixel));
        float depth = unity_OrthoParams.w > .5 ? LinearDepthToEyeDepth(z) : LinearEyeDepth(z,_ZBufferParams);
        a *= saturate((depth + TransformWorldToView(world).z)*3.1);
    }
    float rim = saturate(.42 + uv.y*.65 + (turn-.54)*.47);
    float3 lit = c.rgb*(.23 + .62*rim + .79*rim*rim*rim + .29*p);
    return half4(lit*a, saturate(a));
}

// A silver reflection rolls across a convex surface. On the first hit the
// silver turns to amber and the reflection splits along a hairline fracture.
half4 MirrorSheen(float2 uv, float source, half4 state, float2 pixel)
{
    float x = uv.x, y = uv.y;
    float spent = state.r, flash = state.g, release = state.b;
    float sweep = .5 + .5*sin(2.04*_Seconds);
    float width = .41 + .46*(1-y*y);
    float feather = smoothstep(.0,.54,1-abs(y));
    float edge = (x+.119-.13*y*y) / max(.12,width);
    float limit = feather * (1-smoothstep(.84,1,abs(edge)));
    float3 silver = lerp(float3(1.11,1.22,1.57),float3(1.71,1.23,.62),spent);
    float3 haze = lerp(float3(.26,.156,.52),float3(.49,.186,.041),spent);
    float f = x + .45 + .173*y - .17*y*y;
    float wave = sin(4.14*y + 2.91*_Seconds);
    float sheen = f - .026*wave - .22*sweep;
    float smoothing = max(.008,.61*fwidth(sheen));
    float pin = 1-smoothstep(.0,.018+smoothing,abs(sheen));
    float wash = exp2(-8*abs(sheen));
    float back = exp2(-13*abs(x-.44+.2*y+.213*sweep));
    float glint = exp2(-6.3*abs(y-.47*wave+.28-sweep*.63));
    float fracture = y + .4*x + .232*abs(x-.106) - .041*sin(x*19.6);
    float seam = (1-smoothstep(0,.013+fwidth(fracture),abs(fracture))) * spent * (1-smoothstep(.09,.83,abs(x)));
    float wavefront = length(float2(x*.82,y)) - .87*(1-flash);
    float ripple = exp2(-22*abs(wavefront))*flash;
    float3 view = haze * (.16+.2*wash);
    [branch] if (source > 0)
    {
        float2 screen = GetNormalizedScreenSpaceUV(pixel);
        float2 offset = float2(-.064*x+.016*wash+.007*y,-.072*y+.005*wave);
        offset += float2(.032,.011) * step(0,fracture)*spent + uv*(.031*ripple);
        view += min(1.8,SampleSceneColor(saturate(screen+offset))) * float3(.71,.77,.86);
    }
    float reflected = .133 + .38*wash + .15*back + .26*flash;
    float shine = pin*(.31+.98*glint) + wash*(.087+.28*glint) + .13*back + seam*.67 + ripple*.68;
    float fade = state.a * limit * (1-smoothstep(.09,.94,release-.21*abs(x)));
    float3 color = view*reflected + silver*shine + haze*(.16*wash + .14*back);
    return half4(color*fade,saturate((reflected+.25*shine)*fade));
}

// The plume stretches much faster along the breath than across it. Its bright
// threads break up independently of the denser core instead of forming rings.
half4 EclipseFlow(float2 uv, float seed, half4 color)
{
    float life = uv.x;
    float t = _Seconds;
    float2 stream = float2(3.84*life - 5.78*t + seed, 2.58*uv.y);
    float swirl = noise(stream + float2(0,t*.71));
    float rolls = noise(stream*float2(1.31,1.94) + 1.63*swirl);
    float grains = noise(stream*float2(2.33,4.96) + float2(rolls,swirl)*2.16);
    float edge = uv.y + .23*(swirl-.5) + .18*(rolls-.5);
    float distanceToCore = abs(edge);
    float a = color.a * smoothstep(.0,.094,life) * (1-smoothstep(.918,1,life));
    float flow = (.14 + .47*rolls + .46*grains) * (1-smoothstep(.14,.91,distanceToCore));
    float threads = exp2(-abs(grains + .27*swirl - .77)*33) * smoothstep(.22,.61,rolls);
    float spark = smoothstep(.68,.97,grains + .15*swirl);
    float3 hue = lerp(float3(.281,.074,1.22),color.rgb,smoothstep(.16,.78,swirl));
    float3 bright = lerp(float3(1.81,.46,.19),float3(1.64,.86,2.18),rolls);
    float3 mist = hue*(.23 + flow*.34) + bright*(threads*.98 + .59*spark);
    float3 center = float3(1.94,.97,1.78)*exp2(-distanceToCore*9)*(.27+.74*grains);
    return half4((center + mist*flow)*a,saturate(flow*a*.23));
}

// A moving reflection along a convex edge, with a much dimmer secondary glint.
half4 RimeSheet(float2 uv, float seed, half4 c)
{
    float2 grains = float2(uv.x*8+seed,uv.y*2);
    float streak = noise(grains + float2(-_Seconds*.51,seed));
    float envelope = pow(max(0,sin(uv.x*3.141593)),1.78);
    float center = uv.y + .47 - (uv.x-.5)*(uv.x-.5) - .09*streak;
    float aa = clamp(.62*fwidth(center),.044,.26);
    float glint = 1-smoothstep(.0,.046+aa,abs(center));
    float ghost = 1-smoothstep(.0,.023+aa,abs(center-.23-.07*streak));
    float body = exp2(-abs(center-.12)*3.57)*(1-smoothstep(.62,1,abs(uv.y)));
    float sweep = pow(saturate(.5+.5*cos(5.17*uv.x-3.41*_Seconds+seed)),5);
    float mask = envelope * c.a;
    float3 rim = c.rgb*(.131*body + .18*ghost*sweep + glint*(.39+.47*streak));
    return half4((rim+glint*sweep*.97)*mask,.17*body*mask);
}
