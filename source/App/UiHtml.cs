namespace RaidRescue
{
    internal static class UiHtml
    {
        public const string Content = @"<!doctype html>
<html>
<head>
<meta http-equiv=""X-UA-Compatible"" content=""IE=edge"" />
<meta charset=""utf-8"" />
<title>ScrapLab</title>
<style>
*{box-sizing:border-box}
html,body{width:100%;height:100%;margin:0;overflow:hidden;font-family:""Inter Medium"",""Segoe UI"",Arial,sans-serif;color:#f5f5f2}
body{
 background-color:#151719;
 background-image:
  linear-gradient(rgba(51,136,166,.055) 1px,transparent 1px),
  linear-gradient(90deg,rgba(51,136,166,.055) 1px,transparent 1px),
  radial-gradient(circle at 50% -120px,rgba(32,93,112,.34),transparent 510px);
 background-size:28px 28px,28px 28px,auto;
}
button{font:inherit}
.sm-font{font-family:Shentox,""Arial Black"",""Arial Narrow"",sans-serif}
.window-bar{position:fixed;z-index:100;left:0;right:0;top:0;height:38px;display:flex;align-items:center;
 background:linear-gradient(#303435,#1a1d1e);border:1px solid #070808;border-bottom:2px solid #080909;
 box-shadow:inset 0 1px #55595a,0 2px 8px rgba(0,0,0,.7);cursor:default}
.window-grip{height:100%;flex:1;display:flex;align-items:center;min-width:0;padding-left:12px}
.window-emblem{width:30px;height:30px;flex:0 0 30px;margin-right:8px;position:relative;overflow:visible}
.window-emblem.secret-trigger,.window-emblem.secret-trigger *{cursor:default!important;-ms-user-select:none;user-select:none}
.window-emblem.secret-trigger.armed .window-emblem-mark{animation:secretEmblemUnlock .48s cubic-bezier(.16,.84,.3,1) both}
.window-emblem-mark{position:absolute;left:4px;top:4px;width:22px;height:22px;transform:rotate(45deg);
 background:linear-gradient(145deg,#ffd74f,#efa916);border:2px solid #191b1c;border-radius:4px;
 box-shadow:0 0 0 1px #ffd13b,0 2px 0 #070808}
.logo-letter{position:absolute;left:0;top:0;width:100%;height:100%;display:block;transform:rotate(-45deg);overflow:visible}
.logo-letter .logo-world-core{fill:#102f34;stroke:#171b1c;stroke-width:1.2}
.logo-letter .logo-world-line{fill:none;stroke:#58e4f5;stroke-width:1.25;stroke-linecap:round}
.logo-letter .logo-world-glint{fill:none;stroke:#d4fbff;stroke-width:.6;stroke-linecap:round;opacity:.82}
.window-title{min-width:0;color:#f3f3ee;font:11px Shentox,""Arial Black"",sans-serif;letter-spacing:1px;
 white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-shadow:0 2px #000}
.window-title span{margin-left:9px;color:#8e9495;font:9px ""Inter Medium"",""Segoe UI"",sans-serif;letter-spacing:.5px}
.window-controls{height:100%;display:flex;flex:0 0 auto}
.window-button{position:relative;width:46px;height:36px;padding:0;border:0;border-left:1px solid #101213;
 color:#c7cbcb;background:transparent;cursor:pointer;outline:none}
.window-button:hover{color:#fff;background:#414647}.window-button:active{background:#191b1c}
.window-button.close:hover{background:#c83a22}.window-button.close:active{background:#8f2518}
.window-help-icon{position:absolute;left:50%;top:50%;width:20px;height:20px;display:block;overflow:visible;
 transform:translate(-50%,-50%);color:#ffd046;pointer-events:none}
.window-help-shadow{fill:none;stroke:#111;stroke-width:4}
.window-help-ring{fill:#202324;stroke:#8f6919;stroke-width:2}
.window-help-stem{fill:none;stroke:currentColor;stroke-width:1.8;stroke-linecap:round;stroke-linejoin:round}
.window-help-dot{fill:currentColor}
.window-button.help:hover .window-help-ring{fill:#ffd046;stroke:#fff0a1}
.window-button.help:hover .window-help-icon{color:#272719}
.window-button.minimize:before{content:'';position:absolute;left:17px;top:22px;width:12px;height:2px;background:currentColor}
.window-button.close:before,.window-button.close:after{content:'';position:absolute;left:16px;top:17px;width:14px;height:2px;background:currentColor}
.window-button.close:before{transform:rotate(45deg)}.window-button.close:after{transform:rotate(-45deg)}
.app-scroll{position:fixed;left:0;right:0;top:38px;bottom:0;overflow-y:scroll;overflow-x:hidden;-ms-overflow-style:none}
.scroll-track{display:none;position:fixed;z-index:95;right:4px;top:45px;bottom:7px;width:13px;
 background:#111314;border:1px solid #060707;border-radius:7px;box-shadow:inset 0 0 0 2px #242728,0 1px #4b4f50}
.scroll-track.show{display:block}
.scroll-thumb{position:absolute;left:2px;top:2px;width:7px;min-height:38px;border:1px solid #9b6e12;border-radius:5px;
 background:linear-gradient(90deg,#c88714,#ffd247 48%,#b7770d);box-shadow:inset 1px 0 #fff09a,0 0 5px rgba(255,194,34,.25);
 cursor:pointer}
.scroll-thumb:hover,.scroll-thumb.dragging{border-color:#ffe98d;background:linear-gradient(90deg,#e7a51d,#ffe269 48%,#cf8b12);
 box-shadow:inset 1px 0 #fff8c4,0 0 8px rgba(255,194,34,.48)}
.app-scroll,.save-menu,.item-summary-list,.gameplay-batch-list,.help-body,.secret-category-nav,.secret-mods-list,.creation-result-scroll,.creation-inspector-scroll,.creation-review-list{
 -ms-overflow-style:none;scrollbar-width:none}
.app-scroll::-webkit-scrollbar,.save-menu::-webkit-scrollbar,.item-summary-list::-webkit-scrollbar,
.gameplay-batch-list::-webkit-scrollbar,.help-body::-webkit-scrollbar,.secret-category-nav::-webkit-scrollbar,
.secret-mods-list::-webkit-scrollbar,.creation-result-scroll::-webkit-scrollbar,.creation-inspector-scroll::-webkit-scrollbar,
.creation-review-list::-webkit-scrollbar{width:0!important;height:0!important;background:transparent!important}
.machinery-scroll-track{display:none;position:fixed;width:13px;box-sizing:border-box;background:#111314;border:1px solid #060707;
 border-radius:7px;box-shadow:inset 0 0 0 2px #242728,0 1px #4b4f50;user-select:none}
.machinery-scroll-track.show{display:block}.machinery-scroll-thumb{position:absolute;left:2px;top:2px;width:7px;min-height:34px;
 box-sizing:content-box;border:1px solid #9b6e12;border-radius:5px;background:linear-gradient(90deg,#c88714,#ffd247 48%,#b7770d);
 box-shadow:inset 1px 0 #fff09a,0 0 5px rgba(255,194,34,.25);cursor:pointer}
.machinery-scroll-thumb:before{content:'';position:absolute;left:1px;right:1px;top:50%;height:5px;margin-top:-3px;
 border-top:1px solid #fff0a0;border-bottom:1px solid #8d5d08;background:linear-gradient(#8d5d08 0,#8d5d08 1px,transparent 1px,transparent 3px,#fff0a0 3px,#fff0a0 4px)}
.machinery-scroll-thumb:hover,.machinery-scroll-thumb.dragging{border-color:#ffe98d;background:linear-gradient(90deg,#e7a51d,#ffe269 48%,#cf8b12);
 box-shadow:inset 1px 0 #fff8c4,0 0 8px rgba(255,194,34,.48)}
.hazard{position:relative;height:7px;overflow:hidden;background:#292b2c;border-bottom:1px solid #070808;
 box-shadow:0 2px 8px rgba(0,0,0,.65)}
.hazard:before{content:'';position:absolute;left:-102px;top:0;width:calc(100% + 204px);height:7px;
 background:repeating-linear-gradient(135deg,#f7be22 0,#f7be22 18px,#292b2c 18px,#292b2c 36px);
 background-size:51px 51px;transform:translate3d(-51px,0,0);backface-visibility:hidden;
 animation:mainHazardFlow 3.8s linear infinite}
.hazard.paused:before,.scroll-active .hazard:before,.scroll-active .panel-title strong:before,
.scroll-active .state,.scroll-active .note:before,.scroll-active .tutorial-rail:before,
.scroll-active .tutorial-focus:before{animation-play-state:paused}
.shell{max-width:1040px;margin:0 auto;padding:14px 22px 36px}
.topbar{height:56px;display:flex;align-items:center;justify-content:space-between}
.identity{display:flex;align-items:center}
.brand-mark{width:39px;height:39px;margin:0 13px 0 5px;position:relative;transform:rotate(45deg);
 background:linear-gradient(145deg,#ffd74f,#efa916);border:3px solid #191b1c;border-radius:7px;
 box-shadow:0 0 0 2px #ffd13b,0 4px 0 #070808}
.identity h1{margin:0;color:#fff;font:20px/21px Shentox,""Arial Black"",sans-serif;letter-spacing:1.2px;
 text-shadow:0 2px 0 #000}
.identity p{margin:2px 0 0;color:#ffd046;font:10px/13px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.7px}
.local{color:#afb3b3;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1px;
 border:1px solid #535758;background:#232628;padding:7px 11px;border-radius:10px;box-shadow:inset 0 1px #35393a}
.local b{display:inline-block;width:7px;height:7px;background:#ffd046;border-radius:50%;margin-right:7px;
 box-shadow:0 0 7px #ffd046}

.panel{position:relative;background:#292c2e;border:1px solid #080909;border-radius:16px 16px 3px 16px;
 box-shadow:inset 0 1px #424647,0 5px 15px rgba(0,0,0,.38);animation:panelAssemble .38s cubic-bezier(.18,.86,.33,1) both}
.panel:after{content:'';position:absolute;right:5px;bottom:5px;width:7px;height:7px;border-right:2px solid #636767;border-bottom:2px solid #636767}
.panel-title{height:32px;display:flex;align-items:center;justify-content:space-between;padding:0 13px 0 15px;
 background:#202224;border-bottom:1px solid #090a0a;border-radius:15px 15px 0 0;box-shadow:inset 0 1px #3b3e40}
.panel-title strong{font:12px Shentox,""Arial Black"",sans-serif;letter-spacing:1.25px;color:#fff}
.panel-title strong:before{content:'';display:inline-block;width:5px;height:16px;background:#ffd046;margin-right:9px;
 vertical-align:middle;box-shadow:2px 0 #9c6a00;animation:indicatorPulse 2.2s ease-in-out infinite}
.panel-title span{font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px;color:#9a9e9f}
.selector-panel{margin-bottom:12px;z-index:8}
.diagnostics{animation-delay:.08s}
.selector-body{padding:10px 13px 9px}
.picker{display:flex;align-items:center}
.save-picker{flex:1;position:relative;min-width:0}
.save-display{width:100%;height:43px;position:relative;display:block;text-align:left;overflow:hidden;cursor:pointer;
 border:2px solid #5e6263;border-radius:10px;background:linear-gradient(#202324,#161819);color:#f6f6f1;
 padding:5px 51px 5px 13px;outline:none;box-shadow:inset 0 2px 5px #080909,0 2px #45494a;
 transition:border-color .16s,box-shadow .16s,transform .16s}
.save-display:hover,.save-picker.open .save-display{border-color:#ffd046;box-shadow:inset 0 2px 5px #080909,0 0 0 2px rgba(255,208,70,.16),0 2px #8d650e}
.save-display:active{transform:translateY(1px)}
.save-display:disabled{cursor:not-allowed;opacity:.42;border-color:#74402f;transform:none;
 box-shadow:inset 0 2px 5px #080909,0 2px #311611}
.save-name{display:block;color:#fff;font:12px/16px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.save-meta{display:block;color:#8f9595;font:10px/13px ""Inter Medium"",""Segoe UI"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.save-cog{position:absolute;right:0;top:0;width:39px;height:39px;border-left:1px solid #55595a;background:linear-gradient(#393d3e,#202324)}
.save-cog:before{content:'';position:absolute;left:12px;top:12px;width:11px;height:11px;border-right:3px solid #ffd046;border-bottom:3px solid #ffd046;
 transform:rotate(45deg);transition:transform .22s,top .22s}
.save-picker.open .save-cog:before{top:17px;transform:rotate(225deg)}
.save-menu{display:none;position:absolute;z-index:30;left:4px;right:4px;top:47px;max-height:245px;overflow-y:auto;
 padding:5px 18px 5px 5px;background:#17191a;border:2px solid #ffd046;border-top-width:4px;border-radius:3px 3px 10px 10px;
 box-shadow:0 12px 28px rgba(0,0,0,.78),inset 0 0 0 1px #4d3d11;transform-origin:top}
.save-picker.open .save-menu{display:block;animation:shutterOpen .2s cubic-bezier(.15,.78,.25,1)}
.save-option{position:relative;min-height:48px;padding:8px 12px 7px 15px;border-bottom:1px solid #353839;cursor:pointer;background:#242728;
 transition:background .13s,padding-left .13s}
.save-option:last-child{border-bottom:0}.save-option:hover{padding-left:20px;background:#34332c}
.save-option:hover:before,.save-option.active:before{content:'';position:absolute;left:5px;top:9px;bottom:9px;width:4px;background:#ffd046}
.save-option.active{background:#2f2d25}
.option-name{display:block;color:#f6f6f1;font:11px/15px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.option-meta{display:block;margin-top:3px;color:#939899;font:10px/13px ""Inter Medium"",""Segoe UI"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.save-empty{padding:13px;color:#a4a8a8;font-size:11px;text-align:center}
.picker>*+*{margin-left:9px}
.btn{height:39px;position:relative;border:2px solid #777b7c;border-radius:10px;padding:0 17px;cursor:pointer;
 color:#f5f5f2;background:linear-gradient(#3c4041,#252829);font:11px Shentox,""Arial Black"",sans-serif;
 letter-spacing:.4px;text-shadow:0 2px #000;box-shadow:inset 0 2px #55595a,0 3px 0 #101112;
 transition:transform .14s,border-color .14s,filter .14s}
.btn:hover{border-color:#fff;background:linear-gradient(#4a4e4f,#2b2e30);transform:translateY(-1px)}
.btn:active{top:2px;box-shadow:inset 0 2px #292b2c,0 1px 0 #101112}
.btn:disabled{opacity:.34;cursor:default;top:0;transform:none}
.btn-primary{min-width:124px;color:#292616;border-color:#ffd046;background:linear-gradient(#fff9b5,#ffd046 55%,#e6a91c);
 text-shadow:0 1px rgba(255,255,255,.6);box-shadow:inset 0 2px #fffbc8,0 3px 0 #9a6800;overflow:hidden}
.btn-primary:hover{border-color:#fff3a0;background:linear-gradient(#fffbd2,#ffe675 55%,#f4bd2e)}
.btn-primary:after,.btn-danger:after,.btn-patch:after{content:'';position:absolute;top:-12px;left:-45%;width:28%;height:65px;
 background:linear-gradient(90deg,transparent,rgba(255,255,255,.62),transparent);transform:skewX(-20deg)}
.btn-primary:hover:after,.btn-danger:hover:after,.btn-patch:hover:after{animation:buttonSweep .52s ease-out}
.btn-danger{height:43px;min-width:185px;color:#fff8e3;border-color:#ff6a30;background:linear-gradient(#ef5b27,#bc2e18 62%,#7e1b13);
 box-shadow:inset 0 2px #ff8754,0 3px 0 #55120c;text-shadow:0 2px #5b130d}
.btn-danger:hover{border-color:#ffbd66;background:linear-gradient(#ff7740,#d63c20 62%,#8e2115)}
.btn-patch{height:43px;min-width:185px;color:#252719;border-color:#ffe16b;background:linear-gradient(#fff7a5,#f3c637 58%,#bd8415);
 box-shadow:inset 0 2px #fffbd0,0 3px 0 #74500d;text-shadow:0 1px rgba(255,255,255,.7);overflow:hidden}
.btn-patch:hover{border-color:#fff7bd;background:linear-gradient(#fffbd0,#ffdc58 58%,#d79b20)}
.path-row{display:flex;align-items:center;margin-top:8px;color:#919696;font-size:10px}
.path-label{font:10px Shentox,""Arial Narrow"",sans-serif;color:#ffd046;letter-spacing:.65px;margin-right:9px}
.path{min-width:0;flex:1;font:10px Consolas,monospace;color:#a5aaaa;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}

.banner{position:relative;padding:8px 11px 8px 37px;margin:0 0 9px;border:1px solid;border-radius:7px;
 font-size:11px;line-height:1.45;background:#1e2021;animation:bannerDrop .25s ease-out both}
.banner:before{content:'!';position:absolute;left:12px;top:7px;width:15px;height:15px;line-height:15px;text-align:center;
 transform:rotate(45deg);font:bold 10px Arial}
.banner:after{content:'!';position:absolute;left:12px;top:7px;width:15px;height:15px;line-height:15px;text-align:center;
 color:#25221a;font:bold 10px Arial}
.banner-warn{border-color:#b67b16;color:#e7c06e}.banner-warn:before{background:#ffd046}
.banner-error{border-color:#b93b29;color:#ff9c81}.banner-error:before{background:#f0502b}
.banner-good{border-color:#4d9b8a;color:#9ad8ca}.banner-good:before{background:#69c7ad}

.diagnostics{margin-top:0}
.diagnostic-body{padding:12px 13px 14px}
.stats{display:flex;margin:-4px -4px 8px}
.stat{flex:1;min-width:0;height:67px;margin:4px;padding:9px 10px;background:#202b2f;border:1px solid #3c555e;
 border-radius:3px 12px 3px 12px;box-shadow:inset 0 0 18px rgba(18,104,135,.12),0 2px #121415;
 transition:transform .16s,border-color .16s;animation:dataBoot .3s ease-out both}
.stat:nth-child(2){animation-delay:.04s}.stat:nth-child(3){animation-delay:.08s}.stat:nth-child(4){animation-delay:.12s}.stat:nth-child(5){animation-delay:.16s}
.stat:hover{transform:translateY(-2px);border-color:#6a93a1}
.stat .label{font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1px;color:#8eb4c1;text-transform:uppercase}
.stat .value{margin-top:5px;font:18px Shentox,""Arial Black"",sans-serif;color:#f3f3ed;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.stat .value.small{font-size:14px;margin-top:7px}.stat .value.ok{color:#ffd046}.stat .value.bad{color:#ff633d}.stat .value.accent{color:#ffb52f}

.raid{position:relative;margin-top:11px;background:#242729;border:2px solid #99321f;border-radius:8px 18px 8px 18px;
 box-shadow:inset 0 0 0 2px #351712,inset 0 1px #4b4e4f,0 4px 10px rgba(0,0,0,.38);overflow:hidden;
 animation:raidDock .38s cubic-bezier(.15,.82,.28,1) both}
.raid:before,.raid:after{content:'';position:absolute;z-index:2;width:7px;height:7px;border-radius:50%;
 background:#777b7c;border:2px solid #101112;box-shadow:inset 0 1px #b6b9b9}
.raid:before{left:6px;top:6px}.raid:after{right:6px;bottom:6px}
.raid-head{min-height:67px;padding:10px 16px 10px 17px;background:linear-gradient(90deg,#321713,#242729 43%);
 border-bottom:1px solid #0b0c0c;display:flex;align-items:center}
.tier-badge{width:58px;height:58px;flex:0 0 58px;margin:0 10px 0 0;overflow:visible}
.tier-badge svg{display:block;width:58px;height:58px;overflow:visible}
.tier-shape{fill:#32100c;stroke:#ff6338;stroke-width:3}
.tier-number{fill:#fff2dd;font-family:Shentox,""Arial Black"",sans-serif;font-size:22px;text-anchor:middle}
.raid-name{min-width:185px}.raid-name h4{margin:0;font:14px Shentox,""Arial Black"",sans-serif;letter-spacing:.45px}
.raid-name p{margin:4px 0 0;color:#b4b8b8;font:10px Consolas,monospace}
.raid-meter-wrap{flex:1;margin:0 18px}.meter-label{display:flex;justify-content:space-between;margin-bottom:5px;
 color:#a5aaaa;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.raid-meter{height:12px;padding:2px;background:#111314;border:1px solid #050606;border-radius:4px;display:flex;box-shadow:inset 0 1px 3px #000}
.meter-seg{flex:1;margin-right:2px;background:#3b3d3e;border-bottom:1px solid #151616}.meter-seg:last-child{margin-right:0}
.meter-seg.on{animation:meterCharge .38s ease-out backwards}.meter-seg:nth-child(2){animation-delay:.08s}.meter-seg:nth-child(3){animation-delay:.16s}
.meter-seg:nth-child(4){animation-delay:.24s}.meter-seg:nth-child(5){animation-delay:.32s}
.meter-seg.on.s1{background:linear-gradient(#ffe765,#ffd332)}.meter-seg.on.s2{background:linear-gradient(#ffc34a,#f6a929)}
.meter-seg.on.s3{background:linear-gradient(#ff9835,#ed6f1f)}.meter-seg.on.s4{background:linear-gradient(#f66a2c,#db3d19)}
.meter-seg.on.s5{background:linear-gradient(#f43523,#bd1010)}.meter-seg.super{background:linear-gradient(#8368e7,#4d36a7)}
.state{max-width:150px;color:#d6d7d4;background:#1b1d1e;border:1px solid #5c6061;padding:6px 9px;border-radius:8px;
 font:10px Shentox,""Arial Narrow"",sans-serif;text-align:center;animation:stateBlink 2.8s ease-in-out infinite}
.raid-body{padding:11px 16px 14px}
.mini-grid{display:flex;flex-wrap:wrap;margin:-3px}
.mini{width:20%;padding:3px}.mini>div{height:50px;padding:8px 9px;background:#191b1c;border:1px solid #3e4243;
 border-radius:2px 9px 2px 9px;box-shadow:inset 0 1px #0d0e0e}
.mini span{display:block;color:#969b9b;font:9px Shentox,""Arial Narrow"",sans-serif;text-transform:uppercase;letter-spacing:.55px}
.mini strong{display:block;margin-top:4px;color:#ffd046;font:12px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.section-label{height:23px;margin:10px 0 5px;padding:6px 8px 0;color:#f6f6f1;background:#1d1f20;border-left:4px solid #ffd046;
 font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.9px;text-transform:uppercase}
.chips{display:flex;flex-wrap:wrap;margin:-3px}
.chip{margin:3px;padding:6px 8px;background:#35322a;border:1px solid #a0731d;border-radius:7px 2px 7px 2px;
 color:#e9e6db;font-size:10px;box-shadow:inset 0 1px #554b32;transition:transform .14s,border-color .14s,background .14s}
.chip:hover{transform:translateY(-2px);border-color:#ffd046;background:#413b2d}
.chip b{color:#ffd046;margin-left:4px;font-family:Shentox,""Arial Black"",sans-serif}
.chip.crop{background:#20343a;border-color:#356f82;box-shadow:inset 0 1px #35515a}.chip.crop b{color:#7cd7ee}
.chip.raw{background:#232627;border-color:#4b5051;color:#aeb2b1}.chip.raw b{color:#f0bd3b}
.note{position:relative;margin-top:7px;padding:8px 9px 8px 31px;color:#e5ba64;background:#302a1f;border:1px solid #745319;
 border-radius:3px;font-size:10px;line-height:1.5}.note:before{content:'!';position:absolute;left:10px;top:8px;color:#ffd046;font:bold 13px Arial;
 animation:warningBlink 1.8s ease-in-out infinite}
.repair-bar{display:flex;align-items:center;justify-content:space-between;margin-top:12px;padding:10px 0 1px;border-top:1px solid #4a4d4e}
.repair-bar p{max-width:455px;margin:0;color:#a0a5a5;font-size:10px;line-height:1.55}
.repair-bar p b{color:#ffd046;font-family:Shentox,""Arial Narrow"",sans-serif;letter-spacing:.5px}
.repair-actions{display:flex;align-items:center;white-space:nowrap}.repair-actions .btn+.btn{margin-left:9px}
.empty{text-align:center;padding:36px 15px 40px;color:#8b9090}
.empty .diamond{width:34px;height:34px;margin:0 auto 19px;transform:rotate(45deg);border:3px solid #ffd046;border-radius:5px;background:#272a2b}
.empty .diamond span{display:block;transform:rotate(-45deg);font:bold 18px/28px Arial;color:#ffd046}
.empty h4{margin:0 0 5px;color:#f6f6f2;font:12px Shentox,""Arial Black"",sans-serif;letter-spacing:.5px}
.empty p{margin:0;font-size:11px}
.success-box{padding:16px;background:#202b2f;border:1px solid #3c7581;border-radius:4px 13px 4px 13px}
.success-box .backup-label{font:10px Shentox,""Arial Narrow"",sans-serif;color:#ffd046;letter-spacing:.8px;margin-bottom:7px}
.perf-zone{margin-top:14px;padding-top:12px;border-top:1px solid #4a4d4e}
.perf-shell{overflow:hidden;background:#1c2224;border:1px solid #55747a;border-left:5px solid #ffd046;
 border-radius:4px 16px 4px 16px;box-shadow:inset 0 1px #344246,0 3px 9px rgba(0,0,0,.35)}
.perf-head{display:flex;align-items:center;justify-content:space-between;padding:12px 14px;
 background:linear-gradient(100deg,#273018,#1d2b2f 55%,#173943);border-bottom:1px solid #0d1112}
.perf-title b{display:block;color:#ffd046;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.2px}
.perf-title strong{display:block;margin-top:3px;color:#f5f6f1;font:15px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.perf-title p{margin:5px 0 0;color:#aab4b4;font-size:10px;line-height:1.45}.perf-head .btn{min-width:170px;margin-left:18px}
.perf-body{padding:12px 14px 14px}.perf-progress-card{padding:12px;background:#151b1d;border:1px solid #41626a;border-radius:3px 12px 3px 12px}
.perf-progress-top{display:flex;justify-content:space-between;align-items:flex-start}.perf-progress-copy b{display:block;color:#82dff2;
 font:11px Shentox,""Arial Black"",sans-serif;letter-spacing:.45px}.perf-progress-copy span{display:block;margin-top:4px;color:#929e9f;font-size:9px}
.perf-progress-percent{color:#ffd046;font:20px Shentox,""Arial Black"",sans-serif}.perf-track{height:12px;margin-top:10px;padding:2px;
 background:#090c0d;border:1px solid #34474b;border-radius:4px;overflow:hidden}.perf-fill{height:6px;background:linear-gradient(90deg,#3a8798,#6fd7ed 60%,#ffd046);
 box-shadow:0 0 8px rgba(105,204,229,.38);transition:width .18s ease-out}
.perf-stages{display:flex;margin:10px -2px 0}.perf-stage{flex:1;min-width:0;height:25px;margin:0 2px;padding:7px 3px 0;
 color:#667174;background:#22282a;border:1px solid #343d3f;text-align:center;font:7px Shentox,""Arial Narrow"",sans-serif;
 letter-spacing:.25px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.perf-stage.done{color:#b7ecf5;border-color:#438797;background:#18343a}
.perf-stage.current{color:#28220e;border-color:#ffd046;background:#eab82c;box-shadow:0 0 8px rgba(255,208,70,.22)}
.perf-cancel-row{display:flex;align-items:center;justify-content:space-between;margin-top:11px;color:#899495;font-size:9px}
.perf-cancel{height:33px;min-width:128px;color:#ffc3b2;border-color:#9d3e2b;background:linear-gradient(#5d261b,#35140f)}
.perf-summary{display:flex;margin:-4px -4px 9px}.perf-stat{flex:1;min-width:0;margin:4px;padding:9px 8px;background:#172225;
 border:1px solid #3d646d;border-radius:3px 10px 3px 10px}.perf-stat b{display:block;color:#79d9ee;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.65px}
.perf-stat strong{display:block;margin-top:4px;color:#fff;font:15px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.perf-columns{display:flex;margin:0 -5px}.perf-column{width:50%;padding:0 5px}.perf-subtitle{margin:3px 0 7px;color:#ffd046;
 font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}.perf-world,.perf-category{display:flex;align-items:center;justify-content:space-between;
 min-height:38px;margin-top:5px;padding:7px 9px;background:#151a1b;border:1px solid #374649;border-radius:2px 8px 2px 8px}
.perf-world b,.perf-category b{display:block;color:#eef1ed;font:10px Shentox,""Arial Black"",sans-serif}.perf-world span,.perf-category span{display:block;margin-top:2px;color:#7f8c8e;font-size:8px}
.perf-world strong{color:#75d5ea;font:11px Consolas,monospace}.perf-category-copy{min-width:0;flex:1}.perf-category-value{margin-left:8px;color:#ffd046;font:10px Consolas,monospace}
.perf-category-bar{height:4px;margin-top:5px;background:#263033}.perf-category-bar i{display:block;height:4px;background:linear-gradient(90deg,#4a9bae,#7ee1f3)}
.perf-limit{margin-top:10px;padding:9px 10px;color:#a3acad;background:#27271e;border:1px solid #6b5b25;border-radius:3px;font-size:9px;line-height:1.5}
.perf-message{padding:15px;color:#aeb7b7;background:#151a1b;border:1px solid #3e4b4e;border-radius:3px;font-size:10px;line-height:1.5}
.perf-message b{display:block;margin-bottom:5px;color:#fff;font:12px Shentox,""Arial Black"",sans-serif}.perf-message.bad{color:#ffab94;border-color:#8f3826}
.perf-filters{display:flex;align-items:center;margin:11px 0 7px;padding:7px;background:#121718;border:1px solid #354346;
 border-radius:3px}.perf-filter-label{margin:0 9px 0 3px;color:#798587;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}
.perf-filter{height:29px;margin-right:5px;padding:0 10px;color:#a9b3b4;background:#202729;border:1px solid #3d4b4e;
 border-radius:2px 7px 2px 7px;cursor:pointer;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.45px}
.perf-filter:hover{color:#e9fbff;border-color:#5caabe}.perf-filter.active{color:#171b1c;background:#71d8ed;border-color:#9ceafa;box-shadow:inset 0 1px #d6f9ff}
.perf-hotspot-list{margin-top:8px}.perf-hotspot-empty{padding:23px 15px;color:#879294;background:#151a1b;border:1px dashed #465356;
 text-align:center;font-size:10px}.perf-hotspot-empty b{display:block;margin-bottom:5px;color:#dce3e1;font:12px Shentox,""Arial Black"",sans-serif}
.perf-hotspot{position:relative;margin-top:9px;overflow:hidden;background:linear-gradient(100deg,#1b2224,#202526);
 border:1px solid #566064;border-left:5px solid #d1a42b;border-radius:4px 15px 4px 15px;
 box-shadow:inset 0 1px #343b3d,0 3px 8px rgba(0,0,0,.28);animation:perfCardIn .3s ease both}
.perf-hotspot.heavy{border-left-color:#f0832d}.perf-hotspot.very-heavy{border-left-color:#f04e2b;box-shadow:inset 0 1px #4a3733,0 3px 10px rgba(126,35,20,.28)}
.perf-hotspot-head{display:flex;align-items:center;padding:10px 12px;background:rgba(8,12,13,.34);border-bottom:1px solid #343e40}
.perf-rank{display:flex;align-items:center;justify-content:center;flex:0 0 42px;width:42px;height:42px;margin-right:11px;color:#24200f;
 background:#ffd046;border:2px solid #fff0a0;transform:rotate(45deg);font:13px Shentox,""Arial Black"",sans-serif;box-shadow:0 0 0 2px #151718}
.perf-rank span{transform:rotate(-45deg)}.perf-hotspot-title{min-width:0;flex:1}.perf-hotspot-title b{display:block;color:#fff;
 font:13px Shentox,""Arial Black"",sans-serif;letter-spacing:.35px}.perf-hotspot-title span{display:block;margin-top:4px;color:#75d6eb;font-size:9px}
.perf-severity{min-width:94px;padding:7px 8px;color:#2b220b;background:#d5ab32;border:1px solid #ffe07b;text-align:center;
 font:9px Shentox,""Arial Black"",sans-serif;letter-spacing:.5px}.perf-severity.heavy{color:#301407;background:#ef8a31;border-color:#ffc078}
.perf-severity.very-heavy{color:#fff2eb;background:#c94325;border-color:#ff7857;box-shadow:0 0 8px rgba(231,75,39,.32)}
.perf-confidence{margin-left:7px;padding:6px 7px;color:#8de8f7;background:#15333a;border:1px solid #397886;
 font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.45px}.perf-hotspot-body{padding:11px 12px 12px}
.perf-hotspot-metrics{display:flex;margin:0 -3px 9px}.perf-hotspot-metric{flex:1;min-width:0;margin:0 3px;padding:7px 8px;
 background:#151a1b;border:1px solid #394649;border-radius:2px 8px 2px 8px}.perf-hotspot-metric b{display:block;color:#7d898b;
 font:7px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.55px}.perf-hotspot-metric strong{display:block;margin-top:3px;color:#f4f5f1;
 font:11px Consolas,monospace;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.perf-hotspot-metric.coordinate strong{color:#7bddf0}
.perf-hotspot-compare{padding:8px 9px;color:#c2cece;background:#19292d;border:1px solid #386875;border-radius:2px;font-size:9px}
.perf-hotspot-compare b{color:#82e2f4;font-family:Shentox,""Arial Narrow"",sans-serif}.perf-evidence{display:flex;flex-wrap:wrap;margin:6px -3px 0}
.perf-evidence-item{width:50%;padding:3px}.perf-evidence-item>div{min-height:57px;padding:8px 9px;background:#181c1d;border:1px solid #3b4547;
 border-left:3px solid #d5aa32;border-radius:2px 8px 2px 8px}.perf-evidence-item b{display:block;color:#f0f2ed;font:9px Shentox,""Arial Black"",sans-serif}
.perf-evidence-item span{display:block;margin-top:4px;color:#8e999a;font-size:8px;line-height:1.4}
.perf-evidence-item em{display:block;margin-top:5px;color:#d7b64f;font:normal 7px Consolas,monospace;letter-spacing:.25px}.perf-hotspot-foot{display:flex;align-items:flex-end;
 justify-content:space-between;margin-top:7px;padding-top:7px;border-top:1px solid #343d3f}.perf-hotspot-category{min-width:260px;max-width:470px;flex:1}
.perf-hotspot-category b{display:block;color:#9ba5a5;font:8px Shentox,""Arial Narrow"",sans-serif}.perf-hotspot-category span{display:block;margin-top:3px;color:#727e80;font-size:8px}
.perf-hotspot-category-line{height:5px;margin-top:5px;background:#2a3234}.perf-hotspot-category-line i{display:block;height:5px;background:linear-gradient(90deg,#53aabe,#7de1f3)}
.perf-copy{height:31px;min-width:150px;margin-left:12px;color:#d6f8ff;border-color:#4c98a9;background:linear-gradient(#28515a,#19343a)}
.perf-copy.copied{color:#16280e;border-color:#9ccd4b;background:linear-gradient(#c9ed75,#8fbd3e)}
.perf-report-tools{display:flex;align-items:center;margin:9px 0;padding:9px 10px;background:#151b1d;border:1px solid #3b5960;
 border-radius:3px 11px 3px 11px}.perf-tool-copy{min-width:0;flex:1}.perf-tool-copy b{display:block;color:#f2f4ef;
 font:9px Shentox,""Arial Black"",sans-serif;letter-spacing:.5px}.perf-tool-copy span{display:block;margin-top:3px;color:#849193;font-size:8px;line-height:1.4}
.perf-tool-actions{display:flex;align-items:center;margin-left:12px}.perf-tool-actions .btn{height:31px;min-width:128px;margin-left:6px}
.perf-export{color:#fff1bd;border-color:#9c7a24;background:linear-gradient(#66501d,#3d2f11)}.perf-explore{color:#cff7ff;border-color:#3f8999;background:linear-gradient(#26515a,#17353b)}
.perf-tool-status{margin-top:5px;color:#8fe6f5;font-size:8px}.perf-tool-status.bad{color:#ff9d84}
.perf-explorer{margin:9px 0 11px;overflow:hidden;background:#111719;border:1px solid #4a7882;border-left:4px solid #65cce2;
 border-radius:3px 12px 3px 12px}.perf-explorer-head{display:flex;align-items:center;justify-content:space-between;padding:10px 11px;
 background:linear-gradient(90deg,#17343a,#202728);border-bottom:1px solid #35535a}.perf-explorer-head b{display:block;color:#7de0f3;
 font:10px Shentox,""Arial Black"",sans-serif;letter-spacing:.6px}.perf-explorer-head span{display:block;margin-top:3px;color:#879597;font-size:8px}
.perf-explorer-worlds{display:flex;flex-wrap:wrap;padding:7px 8px 2px}.perf-explorer-world{height:27px;margin:0 5px 5px 0;padding:0 9px;
 color:#a6b3b5;background:#202729;border:1px solid #3d5054;cursor:pointer;font:8px Shentox,""Arial Narrow"",sans-serif}
.perf-explorer-world.active{color:#132226;background:#72d8eb;border-color:#a7effb}.perf-cell-list{padding:3px 8px 7px}
.perf-cell{display:flex;align-items:center;margin-top:5px;padding:7px 9px;background:#192023;border:1px solid #35474b;border-radius:2px 8px 2px 8px}
.perf-cell-coordinate{width:145px;flex:0 0 145px}.perf-cell-coordinate b{display:block;color:#80dff1;font:10px Consolas,monospace}
.perf-cell-coordinate span,.perf-cell-categories span{display:block;margin-top:2px;color:#748184;font-size:7px}.perf-cell-metric{width:112px;flex:0 0 112px}
.perf-cell-metric b{display:block;color:#f1f3ee;font:10px Consolas,monospace}.perf-cell-metric span{display:block;margin-top:2px;color:#758184;font-size:7px}
.perf-cell-categories{min-width:0;flex:1}.perf-cell-categories b{display:block;color:#d6dcda;font:8px Shentox,""Arial Narrow"",sans-serif;
 white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.perf-explorer-page{display:flex;align-items:center;justify-content:space-between;padding:8px 9px;
 color:#839092;background:#171d1f;border-top:1px solid #35464a;font-size:8px}.perf-explorer-page .btn{height:28px;min-width:92px;margin-left:6px}
.creation-station{margin-top:14px;border-top:1px solid #4a4d4e;padding-top:12px}
.world-map-station{margin-top:14px;padding:12px 0 0;border-top:1px solid #4a4d4e}
.world-map-card{position:relative;min-height:106px;padding:16px 190px 14px 76px;overflow:hidden;border:1px solid #3d626b;border-radius:3px 14px 3px 14px;background:linear-gradient(115deg,rgba(70,191,217,.12),transparent 43%),#171e20;box-shadow:inset 0 0 0 2px rgba(0,0,0,.35),0 5px 18px rgba(0,0,0,.24)}
.world-map-card:before{content:'';position:absolute;left:0;right:0;top:0;height:7px;background:repeating-linear-gradient(135deg,#66d9ef 0 18px,#102024 18px 32px)}
.world-map-card:after{content:'';position:absolute;left:0;top:7px;bottom:0;width:5px;background:#66d9ef;box-shadow:0 0 12px rgba(102,217,239,.45)}
.world-map-mark{position:absolute;left:21px;top:31px;width:39px;height:39px;transform:rotate(45deg);border:2px solid #66d9ef;border-radius:4px;background:#102126;box-shadow:0 0 0 3px #090d0f,0 0 14px rgba(102,217,239,.24)}
.world-map-mark span{display:block;width:35px;height:35px;color:#ffd046;text-align:center;font:17px/35px Shentox,""Arial Black"",sans-serif;transform:rotate(-45deg)}
.world-map-copy b{display:block;color:#73dff3;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.15px}.world-map-copy strong{display:block;margin-top:3px;color:#fff;font:16px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}.world-map-copy p{margin:7px 0 0;color:#adb9ba;font-size:10px;line-height:1.5}.world-map-tags{display:flex;flex-wrap:wrap;gap:5px;margin-top:8px}.world-map-tags span{padding:4px 6px;border:1px solid #38555c;background:#101719;color:#87a2a6;font:8px Shentox,""Arial Narrow"",sans-serif}.world-map-action{position:absolute;right:15px;top:37px;width:160px}.world-map-action .btn{width:100%;height:35px}.world-map-action small{display:block;margin-top:7px;color:#73878a;text-align:center;font-size:8px;line-height:1.35}
.creation-station-card{position:relative;min-height:104px;padding:15px 185px 14px 72px;overflow:hidden;
 background:linear-gradient(105deg,#17262b,#20292b 57%,#352d18);border:1px solid #4a8492;border-left:5px solid #6dd8ed;
 border-radius:4px 16px 4px 16px;box-shadow:inset 0 1px #39545a,0 3px 10px rgba(0,0,0,.38)}
.creation-station-card:before{content:'';position:absolute;left:0;right:0;top:0;height:6px;
 background:repeating-linear-gradient(135deg,#67d3e8 0,#67d3e8 18px,#1b2021 18px,#1b2021 36px)}
.creation-station-mark{position:absolute;left:19px;top:28px;width:38px;height:38px;transform:rotate(45deg);
 background:#17343b;border:2px solid #69d5ea;border-radius:4px;box-shadow:0 0 0 2px #0c1213,0 0 12px rgba(105,213,234,.2)}
.creation-station-mark span{display:block;width:34px;height:34px;color:#ffd046;text-align:center;font:17px/34px Shentox,""Arial Black"",sans-serif;transform:rotate(-45deg)}
.creation-station-copy b{display:block;color:#74ddef;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.2px}
.creation-station-copy strong{display:block;margin-top:3px;color:#fff;font:15px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.creation-station-copy p{margin:6px 0 0;color:#a9b4b5;font-size:9px;line-height:1.45}.creation-station-actions{position:absolute;right:14px;top:33px;display:flex;flex-direction:column;width:158px}
.creation-station-actions .btn{height:32px;margin-bottom:6px}.creation-station-counts{display:flex;flex-wrap:wrap;margin:9px -3px 0}
.creation-station-count{min-width:105px;margin:3px;padding:5px 7px;background:#151a1c;border:1px solid #38535a;border-radius:2px 7px 2px 7px}
.creation-station-count b{display:block;color:#ffd046;font:12px Shentox,""Arial Black"",sans-serif}.creation-station-count span{display:block;color:#819093;font:7px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.5px}
.creation-progress{margin-top:10px}.creation-progress-head{display:flex;align-items:center;justify-content:space-between;color:#dff9ff;font:8px Shentox,""Arial Narrow"",sans-serif}
.creation-progress-track{height:7px;margin-top:5px;overflow:hidden;background:#0d1112;border:1px solid #34464a}.creation-progress-fill{height:100%;background:linear-gradient(90deg,#4aabbf,#7be4f5);box-shadow:0 0 8px rgba(105,215,237,.45);transition:width .18s linear}
.creation-layer{display:none;position:fixed;z-index:98;left:0;right:0;top:38px;bottom:0;overflow:hidden;background:#111719}
.creation-layer.show{display:block;animation:patchBayPageIn .23s cubic-bezier(.18,.82,.3,1) both}
.creation-panel{position:absolute;left:12px;right:12px;top:10px;bottom:10px;overflow:hidden;background:#24282a;border:2px solid #62cce1;border-radius:5px 18px 5px 18px;box-shadow:inset 0 0 0 2px #173b43,0 18px 55px #000}
.creation-page-hazard{height:11px;background:repeating-linear-gradient(135deg,#65d0e5 0,#65d0e5 18px,#171b1c 18px,#171b1c 36px)}
.creation-page-head{height:62px;display:flex;align-items:center;padding:0 15px;background:linear-gradient(90deg,#173b44,#232829 62%,#3b321b);border-bottom:1px solid #080a0a}
.creation-page-mark{width:39px;height:39px;flex:0 0 39px;margin-right:13px;transform:rotate(45deg);background:#132c32;border:2px solid #75def2;border-radius:4px;box-shadow:0 0 0 2px #080c0d}
.creation-page-mark span{display:block;width:35px;height:35px;color:#ffd046;text-align:center;font:16px/35px Shentox,""Arial Black"",sans-serif;transform:rotate(-45deg)}
.creation-page-title{min-width:0;flex:1}.creation-page-title strong{display:block;color:#fff;font:16px Shentox,""Arial Black"",sans-serif;letter-spacing:1px}.creation-page-title span{display:block;margin-top:3px;color:#7bd9eb;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.creation-page-meta{margin-right:12px;text-align:right}.creation-page-meta b{display:block;color:#ffd046;font:11px Shentox,""Arial Black"",sans-serif}.creation-page-meta span{display:block;color:#899596;font-size:8px}
.creation-return{height:31px;min-width:105px;color:#d9fbff;background:#1a363d;border:1px solid #58aebf;border-radius:3px 9px 3px 9px;cursor:pointer;font:9px Shentox,""Arial Black"",sans-serif}
.creation-page-body{position:absolute;left:0;right:0;top:73px;bottom:0;padding:9px 12px 66px}.creation-toolbar{display:flex;align-items:center;height:39px;margin-bottom:7px}
.creation-field{height:34px;margin-right:6px;padding:0 10px;color:#edf3f1;background:#131819;border:1px solid #526164;border-radius:3px 9px 3px 9px;outline:none;font:9px Shentox,""Arial Narrow"",sans-serif}
input.creation-field{flex:1;min-width:130px}select.creation-field{min-width:130px;appearance:none;-webkit-appearance:none;padding-right:24px;background-image:linear-gradient(45deg,transparent 50%,#ffd046 50%),linear-gradient(135deg,#ffd046 50%,transparent 50%),linear-gradient(#131819,#131819);background-position:calc(100% - 13px) 14px,calc(100% - 8px) 14px,0 0;background-size:5px 5px,5px 5px,100% 100%;background-repeat:no-repeat}select.creation-field::-ms-expand{display:none}
.creation-filter-toggle{height:34px;min-width:94px;color:#c9f6ff;background:#1a3035;border:1px solid #497984;border-radius:3px 9px 3px 9px;cursor:pointer;font:8px Shentox,""Arial Black"",sans-serif}
.creation-filter-toggle.active{color:#171d1e;background:#6ed8eb;border-color:#b7f4ff}.creation-advanced{display:none;height:76px;margin:-1px 0 7px;padding:5px 7px;background:#171d1f;border:1px solid #384e53;border-radius:2px 9px 2px 9px}
.creation-advanced.show{display:flex;align-items:center;align-content:center;flex-wrap:wrap}.creation-mini-label{display:flex;align-items:center;margin-right:7px;color:#7f8c8e;font:7px Shentox,""Arial Narrow"",sans-serif}.creation-mini-label input{width:45px;height:27px;margin-left:5px;padding:0 5px;color:#fff;background:#101415;border:1px solid #48585b;text-align:center;font:9px Consolas,monospace}
.creation-check{display:flex;align-items:center;margin-right:9px;color:#a6b2b3;font:8px Shentox,""Arial Narrow"",sans-serif}.creation-check input{margin-right:5px;accent-color:#ffd046}
.creation-work{display:flex;position:absolute;left:12px;right:12px;top:57px;bottom:65px}.creation-work.filters-open{top:140px}.creation-list-panel{position:relative;width:64%;margin-right:8px;overflow:hidden;background:#181d1f;border:1px solid #43585d;border-radius:3px 11px 3px 11px}
.creation-list-head{height:28px;display:flex;align-items:center;justify-content:space-between;padding:0 10px;color:#8edff0;background:#20292b;border-bottom:1px solid #34484c;font:8px Shentox,""Arial Black"",sans-serif}.creation-result-scroll{position:absolute;left:0;right:0;top:28px;bottom:0;overflow-y:scroll;overflow-x:hidden;-ms-overflow-style:none;scrollbar-width:none}.creation-result-scroll::-webkit-scrollbar{width:0;height:0}
.creation-virtual-space{position:relative;width:100%}.creation-rows-window{position:absolute;left:0;right:0}.creation-row{position:relative;height:72px;margin:4px 7px;padding:7px 7px 7px 59px;overflow:hidden;background:linear-gradient(90deg,#202628,#1b2021);border:1px solid #465458;border-left:4px solid #5cc9df;border-radius:3px 10px 3px 10px;cursor:pointer}
.creation-row:hover,.creation-row.selected{border-color:#ffd046;background:linear-gradient(90deg,#293135,#262818)}.creation-row.protected{border-left-color:#697274;opacity:.72}.creation-row.uncertain{border-left-color:#e69035}
.creation-row-check{position:absolute;left:7px;top:26px;width:16px;height:16px;accent-color:#ffd046}.creation-row-lock{position:absolute;left:9px;top:25px;color:#8b9495;font-size:14px}.creation-row-icon{position:absolute;left:29px;top:12px;width:38px;height:38px;padding:2px;background:#111617;border:1px solid #8b6b18;border-radius:2px 8px 2px 8px}.creation-row-icon img{display:block;width:32px;height:32px;object-fit:contain}.creation-row-icon span{display:block;color:#ffd046;text-align:center;font:15px/32px Shentox,""Arial Black"",sans-serif}
.creation-row-main{display:flex;align-items:flex-start;justify-content:space-between;min-width:0;padding-left:16px}.creation-row-name{min-width:0}.creation-row-name b{display:block;color:#fff;font:10px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.creation-row-name span{display:block;margin-top:3px;color:#70d1e5;font:7px Shentox,""Arial Narrow"",sans-serif}.creation-row-world{text-align:right;color:#9da6a6;font:7px Consolas,monospace;white-space:nowrap}
.creation-row-metrics{display:flex;margin:7px -2px 0;padding-left:16px}.creation-row-metrics span{margin:0 2px;padding:3px 5px;color:#9ca7a8;background:#121617;border:1px solid #384447;font-size:7px}.creation-row-metrics b{color:#f1f2ed;font-family:Consolas,monospace}.creation-row-storage{color:#ffb06e!important;border-color:#84451e!important}
.creation-inspector{width:36%;overflow:hidden;background:#1b2022;border:1px solid #465a5f;border-radius:3px 11px 3px 11px}.creation-inspector-head{height:53px;padding:9px 10px;background:linear-gradient(90deg,#20353a,#29291f);border-bottom:1px solid #405257}.creation-inspector-head b{display:block;color:#fff;font:11px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.creation-inspector-head span{display:block;margin-top:4px;color:#7fd9eb;font:8px Shentox,""Arial Narrow"",sans-serif}
.creation-tabs{display:flex;height:29px}.creation-tab{flex:1;color:#899596;background:#171c1d;border:0;border-right:1px solid #343e40;border-bottom:1px solid #343e40;cursor:pointer;font:7px Shentox,""Arial Black"",sans-serif}.creation-tab.active{color:#1a2021;background:#ffd046}.creation-inspector-scroll{height:calc(100% - 82px);overflow-y:scroll;overflow-x:hidden;padding:8px 10px;-ms-overflow-style:none;scrollbar-width:none}.creation-inspector-scroll::-webkit-scrollbar{width:0;height:0}
.creation-empty-inspector{padding:28px 10px;color:#758184;text-align:center;font:9px Shentox,""Arial Narrow"",sans-serif}.creation-detail-grid{display:flex;flex-wrap:wrap;margin:-3px}.creation-detail-stat{width:50%;padding:3px}.creation-detail-stat>div{padding:7px;background:#14191a;border:1px solid #354346}.creation-detail-stat b{display:block;color:#6fd4e8;font:7px Shentox,""Arial Narrow"",sans-serif}.creation-detail-stat span{display:block;margin-top:3px;color:#fff;font:10px Consolas,monospace}.creation-safety-line,.creation-item-line{margin-top:5px;padding:7px 8px;background:#151a1b;border:1px solid #394649;border-left:3px solid #6acfe3;color:#9fa9aa;font-size:8px;line-height:1.4}.creation-safety-line.bad{border-left-color:#e65b36;color:#ffc2b2}.creation-item-line{display:flex;align-items:center}.creation-item-line img{width:30px;height:30px;margin-right:7px;object-fit:contain}.creation-item-line b{display:block;color:#fff}.creation-item-line span{margin-left:auto;color:#ffd046;font:10px Shentox,""Arial Black"",sans-serif}
.creation-selection-tray{position:absolute;left:12px;right:12px;bottom:10px;height:47px;display:flex;align-items:center;padding:7px 9px;background:linear-gradient(90deg,#172227,#24291f);border:1px solid #526367;border-left:5px solid #ffd046;border-radius:3px 11px 3px 11px}.creation-selection-copy{min-width:0;flex:1}.creation-selection-copy b{display:block;color:#ffd046;font:10px Shentox,""Arial Black"",sans-serif}.creation-selection-copy span{display:block;margin-top:2px;color:#859193;font-size:8px}.creation-selection-tray .btn{height:30px;margin-left:6px;min-width:105px}.creation-review-btn{color:#fff4d0;border-color:#b98818;background:linear-gradient(#735817,#40300f)}
.hotfix-modal.creation-cleanup-modal{z-index:215}.creation-cleanup-modal .hotfix-dialog{width:680px;border-color:#ef5731}.creation-cleanup-stats{display:flex;flex-wrap:wrap;margin:-3px 0 8px}.creation-cleanup-stat{width:25%;padding:3px}.creation-cleanup-stat div{padding:8px;background:#171b1c;border:1px solid #4a5558}.creation-cleanup-stat b{display:block;color:#f36e4d;font:8px Shentox,""Arial Narrow"",sans-serif}.creation-cleanup-stat span{display:block;margin-top:3px;color:#fff;font:14px Shentox,""Arial Black"",sans-serif}.creation-review-list{max-height:155px;overflow-y:auto;margin:7px 0;padding:5px;background:#141819;border:1px solid #3d484b}.creation-review-list div{padding:5px 7px;border-bottom:1px solid #30383a;color:#adb5b5;font-size:8px}.creation-review-list b{color:#fff}.creation-cleanup-ack{display:block;margin-top:7px;padding:8px;background:#2b2414;border:1px solid #80611b;color:#f2d889;font-size:9px}.creation-cleanup-ack input{margin-right:7px;accent-color:#ffd046}
/* Creation Cleaner readability and selection controls. Keep this block after the base
   cleaner rules so compact legacy font declarations cannot override it. */
.creation-station-copy b{font-size:10px}.creation-station-copy strong{font-size:16px}.creation-station-copy p{font-size:10px}.creation-station-count span{font-size:9px}.creation-progress-head{font-size:10px}
.creation-page-title strong{font-size:18px}.creation-page-title span{font-size:10px}.creation-page-meta b{font-size:12px}.creation-page-meta span{font-size:10px}.creation-return{font-size:10px}
.creation-field{font-size:10px}.creation-filter-toggle{font-size:10px}.creation-mini-label{font-size:9px}.creation-mini-label input{font-size:10px}.creation-check{font-size:9px}
.creation-list-head{padding-right:26px;font-size:9px}.creation-rows-window{right:18px}.creation-row{height:78px;padding-left:88px}.creation-row-icon{left:43px;top:9px;width:48px;height:48px;padding:3px;box-sizing:border-box}.creation-row-icon img{width:100%;height:100%}.creation-row-icon span{font-size:17px;line-height:40px}.creation-row-name b{font-size:11px}.creation-row-name span{font-size:9px}.creation-row-world{font-size:9px;line-height:1.35}.creation-row-metrics{margin-top:8px}.creation-row-metrics span{font-size:8px}
.creation-inspector-head b{font-size:12px}.creation-inspector-head span{font-size:9px}.creation-tab{font-size:9px}.creation-empty-inspector{font-size:10px}.creation-detail-stat b{font-size:9px}.creation-detail-stat span{font-size:11px}.creation-safety-line,.creation-item-line{font-size:9px}.creation-item-line span{font-size:11px}
.creation-selection-copy b{font-size:11px}.creation-selection-copy span{font-size:9px}.creation-selection-tray .btn{font-size:9px}.creation-cleanup-stat b{font-size:9px}.creation-review-list div{font-size:9px}.creation-cleanup-ack{font-size:10px}
.creation-row-check{position:absolute;left:12px;top:28px;width:22px;height:22px;margin:0;padding:0;box-sizing:border-box;overflow:hidden;outline:none;cursor:pointer;color:transparent;font-size:0;background:linear-gradient(145deg,#253236 0,#111719 54%,#090d0e 55%,#151d1f 100%);border:2px solid #506b72;border-radius:3px 7px 3px 7px;box-shadow:inset 0 0 0 2px #080d0e,inset 0 1px rgba(255,255,255,.12),0 2px 0 #080b0c;transition:border-color .14s ease,background .14s ease,box-shadow .14s ease,transform .12s ease}
.creation-row-check:before{content:'';position:absolute;left:6px;top:6px;width:6px;height:6px;box-sizing:border-box;background:#15333a;border:1px solid #71d8eb;box-shadow:0 0 6px rgba(105,212,232,.36);transform:rotate(45deg);transition:width .16s ease,height .16s ease,left .16s ease,top .16s ease,transform .2s cubic-bezier(.2,.8,.25,1.25),background .14s ease,border-color .14s ease}
.creation-row-check:after{content:'';position:absolute;left:7px;top:3px;width:5px;height:10px;box-sizing:border-box;border-right:3px solid #14191a;border-bottom:3px solid #14191a;opacity:0;transform:rotate(45deg) scale(.2);transform-origin:center;filter:drop-shadow(0 1px rgba(255,255,255,.28))}
.creation-row-check:hover{border-color:#7ddbed;background:linear-gradient(145deg,#30454a 0,#172326 54%,#0b1112 55%,#1b292c 100%);box-shadow:inset 0 0 0 2px #080d0e,inset 0 1px rgba(255,255,255,.14),0 2px 0 #080b0c,0 0 9px rgba(91,205,226,.38);transform:translateY(-1px)}
.creation-row-check:hover:not(.locked):before{transform:rotate(135deg) scale(1.12);background:#1c4c56}
.creation-row-check:active{transform:translateY(1px) scale(.94)}
.creation-row-check:focus{border-color:#fff0a0;box-shadow:inset 0 0 0 2px #080d0e,0 0 0 2px #31474c,0 0 10px rgba(255,208,70,.5)}
.creation-row-check.locked{border-color:#ffd046;background:repeating-linear-gradient(135deg,rgba(255,244,175,.3) 0,rgba(255,244,175,.3) 3px,transparent 3px,transparent 7px),linear-gradient(145deg,#ffd957 0,#b27e0b 54%,#725009 55%,#d7a71d 100%);box-shadow:inset 0 0 0 2px #302304,inset 0 1px rgba(255,255,255,.45),0 2px 0 #171003,0 0 10px rgba(255,208,70,.52);animation:creationSelectorEngage .24s cubic-bezier(.2,.82,.28,1.25) both}
.creation-row-check.locked:before{left:2px;top:2px;width:14px;height:14px;background:rgba(255,226,104,.28);border-color:rgba(255,247,199,.72);box-shadow:none;transform:rotate(0)}
.creation-row-check.locked:after{opacity:1;animation:creationCheckStamp .22s .07s cubic-bezier(.2,.82,.28,1.4) both}
@keyframes creationSelectorEngage{0%{transform:scale(1)}42%{transform:scale(.86)}75%{transform:scale(1.08)}100%{transform:scale(1)}}
@keyframes creationCheckStamp{0%{opacity:0;transform:rotate(45deg) scale(.2)}65%{opacity:1;transform:rotate(45deg) scale(1.18)}100%{opacity:1;transform:rotate(45deg) scale(1)}}
.creation-row-lock{left:15px;top:28px}
@media (prefers-reduced-motion:reduce){.creation-row-check,.creation-row-check:before,.creation-row-check:after{transition:none!important;animation:none!important}.creation-row-check.locked:after{opacity:1;transform:rotate(45deg) scale(1)}}
.drop-zone{margin-top:14px;border-top:1px solid #4a4d4e;padding-top:12px}
.drop-zone-head{display:flex;align-items:center;justify-content:space-between;padding:10px 12px;
 background:linear-gradient(100deg,#17333d,#222728 58%,#352c18);border:1px solid #407384;border-left:5px solid #69cce5;
 border-radius:4px 14px 4px 14px;box-shadow:inset 0 1px #31515b,0 2px #121415}
.drop-zone-title{min-width:0}.drop-zone-title b{display:block;color:#76d5eb;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.2px}
.drop-zone-title strong{display:block;margin-top:3px;color:#f5f6f1;font:15px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.drop-zone-summary{display:flex;align-items:center;margin-left:14px}.drop-count{padding:6px 9px;margin-right:8px;color:#c4cbca;background:#16191a;
 border:1px solid #495557;border-radius:3px;font-size:9px}.drop-count b{color:#ffd046;font:11px Shentox,""Arial Black"",sans-serif}
.drop-collapse{display:flex;align-items:center;justify-content:center;flex:0 0 31px;width:31px;height:31px;margin-right:8px;padding:0;
 color:#bdecf5;background:linear-gradient(#293437,#171b1c);border:1px solid #54818b;border-radius:3px 9px 3px 9px;
 box-shadow:inset 0 1px #435256,0 2px #0d1011;cursor:pointer;transition:border-color .14s,background .14s,transform .14s}
.drop-collapse:hover{color:#fff;border-color:#82dff2;background:linear-gradient(#365057,#1c272a);transform:translateY(-1px)}
.drop-collapse:active{transform:translateY(1px)}.drop-collapse svg{display:block;width:17px;height:17px;overflow:visible;
 transition:transform .18s ease}.drop-collapse path{fill:none;stroke:currentColor;stroke-width:2.4;stroke-linecap:square;stroke-linejoin:miter}
.drop-collapse.is-collapsed svg{transform:rotate(180deg)}.drop-items-body[hidden]{display:none}
.drop-zone-summary .btn+.btn{margin-left:8px}.btn-expired{height:43px;min-width:174px;color:#30260d;border-color:#e6ae24;
 background:linear-gradient(#ffe681,#eab62d 58%,#a66b12);box-shadow:inset 0 2px #fff3aa,0 3px 0 #65420c;
 text-shadow:0 1px rgba(255,255,255,.45);overflow:hidden}.btn-expired:hover{border-color:#fff0a0;background:linear-gradient(#fff0a0,#f7c842 58%,#bd7c18)}
.btn-expired:disabled{color:#8f8a7a;border-color:#59574e;background:#353633;box-shadow:inset 0 1px #52534f,0 3px #171816;text-shadow:none}
.btn-summary{height:43px;min-width:126px;color:#c8f5ff;border-color:#4faec4;background:linear-gradient(#285b68,#1b3c44 62%,#12292f);
 box-shadow:inset 0 2px #3f7885,0 3px #0a171a}.btn-summary:hover{color:#fff;border-color:#8ce6f8;background:linear-gradient(#347182,#214b56 62%,#15343b)}
.drop-scan-panel{position:relative;margin-top:10px;padding:19px 210px 19px 20px;min-height:92px;overflow:hidden;
 background:linear-gradient(105deg,#1d2426,#202829 60%,#173541);border:1px solid #46646b;border-left:5px solid #69cce5;
 border-radius:4px 16px 4px 16px;box-shadow:inset 0 1px #344246,0 3px 9px rgba(0,0,0,.35)}
.drop-scan-panel:before{content:'';position:absolute;right:176px;top:-35px;width:86px;height:150px;transform:rotate(22deg);
 background:rgba(99,211,235,.06);border-left:1px solid rgba(112,222,244,.18)}
.drop-scan-panel b{display:block;color:#f4f7f3;font:14px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.drop-scan-panel p{margin:7px 0 0;color:#aab4b4;font-size:10px;line-height:1.5}.drop-scan-panel .btn{position:absolute;right:18px;top:24px;width:170px}
.drop-grid{display:flex;flex-wrap:wrap;margin:5px -5px -5px}
.drop-wrap{width:50%;padding:5px;animation:dropDock .3s cubic-bezier(.16,.83,.3,1) both}
.drop-wrap:nth-child(2){animation-delay:.035s}.drop-wrap:nth-child(3){animation-delay:.07s}.drop-wrap:nth-child(4){animation-delay:.105s}
.drop-card{position:relative;min-height:145px;padding:12px 12px 9px 105px;overflow:hidden;background:#202426;
 border:1px solid #536064;border-top:3px solid #54b7d0;border-radius:5px 15px 5px 15px;
 box-shadow:inset 0 1px #3a4143,0 3px 9px rgba(0,0,0,.34);transition:border-color .15s,transform .15s}
.drop-card:hover{border-color:#79d9ee;transform:translateY(-2px)}.drop-card:after{content:'';position:absolute;right:5px;bottom:5px;
 width:6px;height:6px;border-right:2px solid #718084;border-bottom:2px solid #718084}
.drop-icon-frame{position:absolute;left:13px;top:13px;width:78px;height:78px;padding:5px;background:linear-gradient(145deg,#384044,#171a1b);
 border:2px solid #d8a322;border-radius:5px 16px 5px 16px;box-shadow:inset 0 0 0 2px #17191a,0 3px #0c0d0e}
.drop-icon{display:block;width:64px;height:64px;object-fit:contain}.drop-icon-fallback{display:flex;align-items:center;justify-content:center;
 width:64px;height:64px;color:#ffd046;background:#252b2d;font:24px Shentox,""Arial Black"",sans-serif}
.drop-quantity{position:absolute;right:-6px;bottom:-7px;min-width:27px;height:25px;padding:0 6px;color:#27210c;text-align:center;
 background:#ffd046;border:2px solid #161819;border-radius:10px 3px 10px 3px;font:12px/21px Shentox,""Arial Black"",sans-serif;
 box-shadow:0 0 0 1px #d79b18}
.drop-copy{min-width:0;padding-right:3px}.drop-kind{display:block;color:#6fcce3;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1px;text-transform:uppercase}
.drop-name{display:block;margin-top:3px;color:#fff;font:13px/16px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.drop-description{height:29px;margin:4px 0 6px;color:#aeb5b4;font-size:9px;line-height:1.45;overflow:hidden}
.drop-life{display:inline-block;padding:4px 7px;color:#c7e7ee;background:#17272c;border:1px solid #386d7b;border-radius:7px 2px 7px 2px;
 font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.45px}.drop-life.soon{color:#ffd090;background:#332718;border-color:#a46d18}
.drop-life.expired{color:#ffb29d;background:#351915;border-color:#9e3a26}
.drop-detail-row{display:flex;flex-wrap:wrap;margin:7px -2px 0}.drop-detail{margin:2px;padding:4px 6px;color:#969e9e;background:#171a1b;
 border:1px solid #3b4244;border-radius:2px;font-size:8px}.drop-detail b{color:#e8eae6;font-family:Consolas,monospace;font-weight:normal}
.drop-detail.drop-value{border-color:#80631c;background:#292413}.drop-detail.drop-value b{color:#ffd046;font-family:Shentox,""Arial Black"",sans-serif}
.drop-remove{position:absolute;left:13px;top:101px;width:78px;height:31px;padding:0;color:#ffd4c8;background:linear-gradient(#692518,#44150f);
 border:1px solid #c64b2e;border-radius:4px 9px 4px 9px;cursor:pointer;font:8px Shentox,""Arial Black"",sans-serif;letter-spacing:.35px;
 box-shadow:inset 0 1px #9a3925,0 2px #100706;text-shadow:0 1px #210604}
.drop-remove:hover{color:#fff3dc;border-color:#ff8b61;background:linear-gradient(#8b321f,#57190f)}
.drop-remove:disabled{cursor:default;opacity:.35}.drop-empty{padding:20px 12px 8px;text-align:center;color:#7f8889;font-size:10px}
.drop-warning{margin-top:9px;padding:8px 10px;color:#d5aa5e;background:#2d271b;border:1px solid #6f521b;border-radius:3px;font-size:9px;line-height:1.45}
.item-clear-modal{z-index:190}.item-clear-modal .hotfix-dialog{width:650px;border-color:#ef5932}
.item-confirm-preview{display:flex;align-items:center;margin:0 0 11px;padding:10px 11px;background:#171a1b;border:1px solid #4b5355;border-radius:4px 13px 4px 13px}
.item-confirm-icon{position:relative;box-sizing:border-box;width:66px;height:66px;min-width:66px;max-width:66px;min-height:66px;max-height:66px;
 flex:0 0 66px;margin-right:13px;padding:4px;background:#282e30;border:2px solid #d9a31f;border-radius:4px 13px 4px 13px}
.item-confirm-icon img{display:block;width:54px;height:54px;object-fit:contain}.item-confirm-fallback{position:absolute;left:4px;right:4px;top:4px;bottom:4px;
 width:auto;height:auto;color:#ffd046;text-align:center;font:20px/54px Shentox,""Arial Black"",sans-serif;white-space:nowrap}
.item-confirm-copy{min-width:0}.item-confirm-copy b{display:block;color:#fff;font:14px Shentox,""Arial Black"",sans-serif}
.item-confirm-copy span{display:block;margin-top:5px;color:#9ca4a4;font-size:10px;line-height:1.4}.item-clear-modal .hotfix-confirm{min-width:214px}
.item-summary-modal{z-index:195;background:radial-gradient(circle at 50% 38%,rgba(38,135,157,.3),rgba(4,6,7,.95) 67%)}
.item-summary-modal .hotfix-dialog{width:720px;border-color:#69cce5;box-shadow:inset 0 0 0 2px #214d57,0 22px 70px #000}
.item-summary-modal .hotfix-hazard{background:repeating-linear-gradient(135deg,#69cce5 0,#69cce5 18px,#1a1c1d 18px,#1a1c1d 36px)}
.item-summary-modal .hotfix-head{background:linear-gradient(90deg,#173d47,#292b2c 58%,#3b321b)}
.item-summary-modal .hotfix-title strong{color:#8ce6f8}.item-summary-emblem{width:58px;height:58px;min-width:58px;max-width:58px;min-height:58px;max-height:58px;
 flex:0 0 58px;margin-right:16px}.item-summary-emblem svg{display:block;width:58px;height:58px;overflow:visible}
.item-summary-emblem polygon{fill:#142b31;stroke:#69cce5;stroke-width:3;stroke-linejoin:round;filter:drop-shadow(0 0 2px #081012)}
.item-summary-emblem text{fill:#ffd046;text-anchor:middle;font:19px Shentox,""Arial Black"",sans-serif}
.item-summary-stats{display:flex;margin:0 -4px 10px}.item-summary-stat{flex:1;margin:0 4px;padding:9px 11px;background:#171b1c;border:1px solid #46575b;border-radius:3px 10px 3px 10px}
.item-summary-stat b{display:block;color:#74d5eb;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.item-summary-stat strong{display:block;margin-top:3px;color:#fff;font:17px Shentox,""Arial Black"",sans-serif}
.item-summary-scroll-shell{position:relative;height:390px;padding-right:18px;overflow:hidden}.item-summary-list{display:flex;flex-wrap:wrap;align-content:flex-start;height:390px;
 margin:-3px;overflow-y:scroll;overflow-x:hidden;-ms-overflow-style:none;scrollbar-width:none}.item-summary-list::-webkit-scrollbar{width:0;height:0}
.item-summary-row{display:flex;align-items:center;width:calc(50% - 6px);min-height:70px;margin:3px;padding:7px 9px;
 background:linear-gradient(90deg,#1b2021,#222728);border:1px solid #485356;border-left:4px solid #69cce5;border-radius:3px 12px 3px 12px}
.item-summary-icon{box-sizing:border-box;width:54px;height:54px;min-width:54px;max-width:54px;min-height:54px;max-height:54px;flex:0 0 54px;
 margin-right:10px;padding:4px;background:#272d2f;border:2px solid #a77d1a;border-radius:3px 10px 3px 10px;overflow:hidden}
.item-summary-icon img{display:block;width:42px;height:42px;object-fit:contain}.item-summary-icon span{display:flex;align-items:center;justify-content:center;width:42px;height:42px;color:#ffd046;font:17px Shentox,""Arial Black"",sans-serif}
.item-summary-copy{min-width:0;flex:1}.item-summary-copy b{display:block;color:#fff;font:12px Shentox,""Arial Black"",sans-serif;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.item-summary-copy span{display:block;margin-top:4px;color:#829193;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.45px}
.item-summary-amount{width:52px;flex:0 0 52px;text-align:right;margin-left:7px}.item-summary-amount strong{display:block;color:#ffd046;font:18px Shentox,""Arial Black"",sans-serif}
.item-summary-amount span{display:block;margin-top:3px;color:#aeb5b4;font-size:8px}.item-summary-empty{padding:28px;text-align:center;color:#899293;background:#171a1b;border:1px solid #41494b}
.item-summary-scroll-track{position:absolute;right:1px;top:0;bottom:0;width:13px;background:#111314;border:1px solid #060707;
 box-shadow:inset 0 0 0 2px #242728,0 1px #4b4f50;border-radius:7px}.item-summary-scroll-track:before,.item-summary-scroll-track:after{content:'';position:absolute;left:3px;width:0;height:0;border-left:3px solid transparent;border-right:3px solid transparent}
.item-summary-scroll-track:before{top:4px;border-bottom:5px solid #ffd046}.item-summary-scroll-track:after{bottom:4px;border-top:5px solid #ffd046}
.item-summary-scroll-thumb{position:absolute;left:2px;top:15px;width:7px;min-height:38px;background:linear-gradient(90deg,#c88714,#ffd247 48%,#b7770d);
 border:1px solid #9b6e12;border-radius:5px;box-shadow:inset 1px 0 #fff09a,0 0 5px rgba(255,194,34,.25);cursor:pointer}
.item-summary-scroll-thumb:before{content:'';position:absolute;left:1px;right:1px;top:50%;height:5px;margin-top:-3px;border-top:1px solid #fff0a0;border-bottom:1px solid #8d5d08;
 background:linear-gradient(#8d5d08 0,#8d5d08 1px,transparent 1px,transparent 3px,#fff0a0 3px,#fff0a0 4px)}
.item-summary-scroll-thumb:hover,.item-summary-scroll-thumb.dragging{border-color:#ffe98d;background:linear-gradient(90deg,#e7a51d,#ffe269 48%,#cf8b12);box-shadow:inset 1px 0 #fff8c4,0 0 8px rgba(255,194,34,.48)}
.item-summary-scroll-thumb.disabled{opacity:.2;box-shadow:none}
.footer{text-align:center;margin-top:10px;color:#777c7c;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.55px}

.hotfix-modal{display:none;position:fixed;top:0;right:0;bottom:0;left:0;z-index:24;padding:22px;
 background:radial-gradient(circle at 50% 40%,rgba(118,27,13,.27),rgba(4,5,5,.94) 64%);align-items:center;justify-content:center}
.hotfix-modal.show{display:flex;animation:hotfixBackdrop .2s ease-out both}
.hotfix-dialog{position:relative;width:560px;max-width:100%;overflow:hidden;background:#242729;border:2px solid #e34825;
 border-radius:8px 22px 8px 22px;box-shadow:inset 0 0 0 2px #511b13,0 22px 70px #000;
 animation:hotfixDeploy .3s cubic-bezier(.16,.82,.28,1) both}
.hotfix-hazard{height:13px;border-bottom:2px solid #0c0d0d;
 background:repeating-linear-gradient(135deg,#ffd046 0,#ffd046 18px,#1a1c1d 18px,#1a1c1d 36px);
 background-size:51px 51px;animation:hazardMove 1.1s linear infinite}
.hotfix-head{display:flex;align-items:center;padding:16px 19px 14px;background:linear-gradient(90deg,#461a13,#292b2c 58%);border-bottom:1px solid #090a0a}
.hotfix-alert{width:47px;height:47px;flex:0 0 47px;margin-right:16px;position:relative}
.hotfix-alert:before{content:'';position:absolute;left:50%;top:50%;width:30px;height:30px;margin:-15px 0 0 -15px;transform:rotate(45deg);
 box-sizing:border-box;background:#38100b;border:3px solid #ff5c35;border-radius:4px;box-shadow:0 0 0 2px #170907,0 0 15px rgba(255,73,39,.35);
 animation:dangerPulse 1.45s ease-in-out infinite}
.hotfix-alert span{position:absolute;z-index:2;left:50%;top:50%;width:30px;height:30px;margin:-15px 0 0 -15px;font-size:0}
.hotfix-alert span:before,.hotfix-alert span:after{content:'';position:absolute;left:13px;width:4px;background:#fff1d8;
 box-shadow:0 2px #61160d}
.hotfix-alert span:before{top:5px;height:13px;border-radius:2px 2px 1px 1px}
.hotfix-alert span:after{top:21px;height:4px;border-radius:50%}
.hotfix-title{min-width:0}.hotfix-title strong{display:block;color:#ff7654;font:15px Shentox,""Arial Black"",sans-serif;letter-spacing:.75px}
.hotfix-title span{display:block;margin-top:5px;color:#d7d8d4;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.hotfix-body{padding:15px 19px 16px}.hotfix-intro{margin:0 0 11px;color:#d4d6d4;font-size:12px;line-height:1.5}
.hotfix-checks{margin:0;padding:0;list-style:none;border:1px solid #464a4b;background:#1a1c1d}
.hotfix-checks li{position:relative;padding:8px 10px 8px 34px;border-bottom:1px solid #343738;color:#bfc3c2;font-size:11px;line-height:1.35}
.hotfix-checks li:last-child{border-bottom:0}.hotfix-checks li:before{content:'✓';position:absolute;left:11px;top:7px;color:#ffd046;
 font:bold 13px Arial;text-shadow:0 0 7px rgba(255,208,70,.35)}
.hotfix-stop{position:relative;margin-top:11px;padding:10px 12px 10px 38px;color:#ffd1c4;background:#3a1712;border:1px solid #a93823;
 border-radius:3px;font:11px/1.4 Shentox,""Arial Narrow"",sans-serif;letter-spacing:.35px}
.hotfix-stop:before{content:'!';position:absolute;left:13px;top:8px;width:17px;height:17px;color:#fff2d5;text-align:center;
 font:bold 13px/17px Arial;background:#d84324;border:1px solid #ff8a63;border-radius:50%;animation:stopFlash 1.3s ease-in-out infinite}
.hotfix-foot{display:flex;align-items:center;justify-content:space-between;padding:13px 19px 16px;border-top:1px solid #454849;background:#202223}
.hotfix-foot-note{max-width:235px;color:#929797;font-size:10px;line-height:1.4}.hotfix-buttons{display:flex;align-items:center}
.hotfix-buttons .btn+.btn{margin-left:9px}.hotfix-confirm{min-width:174px;overflow:hidden;color:#fff5dc;border-color:#ff6a3b;
 background:linear-gradient(#f05a31,#b82717 62%,#74160e);box-shadow:inset 0 2px #ff8967,0 3px 0 #4d0e09;text-shadow:0 2px #5a100a}
.hotfix-confirm:hover{border-color:#ffc06b;background:linear-gradient(#ff754d,#d53620 62%,#881b10)}
.hotfix-confirm:before{content:'';position:absolute;top:0;bottom:0;left:-55%;width:42%;
 background:linear-gradient(90deg,transparent,rgba(255,222,130,.45),transparent);transform:skewX(-18deg);animation:dangerSweep 2.1s ease-in-out infinite}
.hotfix-confirm span{display:inline-block;margin-right:7px;width:17px;height:17px;border-radius:50%;color:#65130c;background:#ffd046;
 font:bold 12px/17px Arial;text-shadow:none;vertical-align:middle;animation:buttonDanger 1.25s ease-in-out infinite}
.update-modal{display:none;position:fixed;left:0;right:0;top:0;bottom:0;z-index:210;padding:22px;align-items:center;justify-content:center;
 background:radial-gradient(circle at 50% 36%,rgba(29,115,139,.34),rgba(4,6,7,.95) 67%)}
.update-modal.show{display:flex;animation:hotfixBackdrop .22s ease-out both}
.update-dialog{position:relative;width:680px;max-width:100%;overflow:hidden;background:#222729;border:2px solid #72d3e9;
 border-radius:8px 23px 8px 23px;box-shadow:inset 0 0 0 2px #234d58,0 24px 76px #000;animation:updateDeploy .34s cubic-bezier(.15,.84,.26,1) both}
.update-hazard{position:relative;height:13px;overflow:hidden;border-bottom:2px solid #090a0a;background:#192022}
.update-hazard:before{content:'';position:absolute;left:-72px;top:0;width:calc(100% + 144px);height:13px;
 background:repeating-linear-gradient(135deg,#72d3e9 0,#72d3e9 17px,#1a1d1e 17px,#1a1d1e 34px);
 animation:updateHazard 1.25s steps(24,end) infinite}
.update-head{display:flex;align-items:center;padding:17px 21px 15px;background:linear-gradient(100deg,#18343d,#262a2b 56%,#37301e);border-bottom:1px solid #090a0a}
.update-emblem{width:58px;height:58px;flex:0 0 58px;margin-right:16px}.update-emblem svg{display:block;width:58px;height:58px;overflow:visible}
.update-emblem-shadow{fill:#090a0a;stroke:#090a0a;stroke-width:6;stroke-linejoin:round}.update-emblem-rim{fill:#ffd046;stroke:#151718;stroke-width:3;stroke-linejoin:round}
.update-emblem-face{fill:#20353b;stroke:#83def2;stroke-width:2;stroke-linejoin:round}.update-emblem-arrow{fill:none;stroke:#fff4a5;stroke-width:5;stroke-linecap:square;stroke-linejoin:miter}
.update-heading{min-width:0}.update-heading strong{display:block;color:#f7f8f3;font:16px Shentox,""Arial Black"",sans-serif;letter-spacing:.8px}
.update-heading span{display:block;margin-top:4px;color:#79d4ea;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.1px}
.update-body{padding:16px 21px 17px}.update-intro{margin:0 0 13px;color:#d5d8d6;font-size:12px;line-height:1.5}
.update-version-rail{display:flex;align-items:center;padding:13px;background:#171a1b;border:1px solid #4a5558;border-radius:4px 13px 4px 13px;box-shadow:inset 0 2px 5px #090a0a}
.update-version-node{width:176px;flex:0 0 176px}.update-version-node b{display:block;color:#778184;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.9px}
.update-version-node strong{display:block;margin-top:4px;color:#e8e9e5;font:19px Shentox,""Arial Black"",sans-serif;letter-spacing:.5px}
.update-version-node.latest{text-align:right}.update-version-node.latest b{color:#ffd046}.update-version-node.latest strong{color:#fff1a2}
.update-flow{position:relative;flex:1;height:24px;margin:0 15px;overflow:hidden}.update-flow:before{content:'';position:absolute;left:0;right:0;top:11px;height:3px;background:#35484d;border-top:1px solid #6d8c94}
.update-flow:after{content:'';position:absolute;left:4px;top:6px;width:11px;height:11px;border-top:4px solid #70d4ea;border-right:4px solid #70d4ea;
 transform:rotate(45deg);animation:updatePacket 1.35s ease-in-out infinite}
.update-proof{display:flex;margin:11px -4px 0}.update-proof div{flex:1;margin:0 4px;padding:8px 9px;color:#9fa7a7;background:#1a1d1e;border:1px solid #3f4749;
 border-radius:3px;font-size:9px;line-height:1.4}.update-proof b{display:block;margin-bottom:3px;color:#7ed9ec;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}
.update-status{margin-top:11px;padding:9px 11px;color:#a7b1b2;background:#192124;border:1px solid #3f6068;border-radius:3px;font-size:10px;line-height:1.45}
.update-status.bad{color:#ffd0c4;background:#371914;border-color:#9d3e29}.update-status.good{color:#b8eadf;background:#183129;border-color:#3d7c6e}
.update-progress{display:none;height:8px;margin-top:10px;padding:2px;background:#0d1011;border:1px solid #465052;border-radius:5px;overflow:hidden}
.update-progress span{display:block;width:0;height:100%;background:linear-gradient(90deg,#3d8ca0,#78d9ed 72%,#ffd046);
 box-shadow:0 0 8px rgba(120,217,237,.45);transition:width .18s ease-out}
.update-modal.installing .update-progress{display:block}.update-modal.installing .update-flow:after{animation-duration:.65s}
.update-foot{display:flex;align-items:center;justify-content:space-between;padding:13px 21px 16px;background:#1e2223;border-top:1px solid #454c4e}
.update-foot-note{max-width:270px;color:#899597;font-size:9px;line-height:1.45}.update-buttons{display:flex;align-items:center}.update-buttons .btn+.btn{margin-left:8px}
.update-install{min-width:174px;overflow:hidden;color:#2b250d;border-color:#ffe072;background:linear-gradient(#fff08a,#ffd046 58%,#d99a14);
 box-shadow:inset 0 2px #fff9c4,0 3px 0 #76540d;text-shadow:0 1px rgba(255,255,255,.45)}
.update-install:hover{border-color:#fff5af;background:linear-gradient(#fff6ad,#ffda55 58%,#e9a51b)}
.update-install:before{content:'';position:absolute;top:0;bottom:0;left:-50%;width:36%;background:linear-gradient(90deg,transparent,rgba(255,255,255,.68),transparent);
 transform:translate3d(0,0,0) skewX(-18deg);animation:updateButtonSweep 2.4s ease-in-out infinite}
.update-install:disabled{cursor:not-allowed;color:#7e8382;border-color:#52595a;background:#333738;box-shadow:inset 0 1px #525859,0 3px 0 #151718;text-shadow:none}
.update-install:disabled:before{display:none}
.update-toast{position:fixed;right:24px;bottom:24px;z-index:225;width:390px;max-width:calc(100% - 48px);padding:12px 40px 12px 15px;
 color:#c7d0cf;background:#202728;border:1px solid #5790a0;border-left:5px solid #71d3e9;border-radius:4px 13px 4px 13px;
 box-shadow:0 14px 40px #000;opacity:0;visibility:hidden;transform:translate3d(18px,0,0);transition:opacity .2s,transform .25s,visibility .25s}
.update-toast.show{opacity:1;visibility:visible;transform:translate3d(0,0,0)}.update-toast.good{border-left-color:#58d5a8}.update-toast.bad{border-color:#9d422d;border-left-color:#ff6840}
.update-toast b{display:block;color:#f4f5ef;font:10px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}.update-toast span{display:block;margin-top:4px;font-size:10px;line-height:1.45}
.update-toast button{position:absolute;right:8px;top:8px;width:25px;height:25px;padding:0;color:#aab2b2;background:#181b1c;border:1px solid #4e5759;border-radius:3px;cursor:pointer;font:bold 14px Arial}
.dependency-modal{z-index:170}
.dependency-modal .hotfix-dialog{width:720px;border-color:#e5ad22;box-shadow:inset 0 0 0 2px #58440f,0 22px 70px #000}
.dependency-modal .hotfix-head{background:linear-gradient(90deg,#403515,#292b2c 58%,#18333c)}
.dependency-modal .hotfix-title strong{color:#ffd046}
.dependency-modal .hotfix-foot-note{max-width:210px}.dependency-modal .hotfix-confirm{min-width:330px;font-size:9px}
.developer-command-modal{z-index:175}
.developer-command-modal .hotfix-dialog{width:650px;border-color:#d9a31d;box-shadow:inset 0 0 0 2px #58440f,0 22px 70px #000}
.developer-command-modal .hotfix-head{background:linear-gradient(90deg,#403515,#292b2c 58%,#17313a)}
.developer-command-modal .hotfix-title strong{color:#ffd046}
.developer-command-modal .hotfix-confirm{min-width:225px}
.command-access-grid{display:flex;margin:0 -5px 11px}
.command-access-option{position:relative;flex:1;min-height:102px;margin:0 5px;padding:12px 13px 11px 47px;text-align:left;cursor:pointer;outline:0;
 color:#b7bdbc;background:#1b1e1f;border:2px solid #4b5355;border-radius:4px 13px 4px 13px;box-shadow:inset 0 1px #303536}
.command-access-option:hover{border-color:#7c979e;background:#20282b}.command-access-option.selected{color:#e8e9e5;border-color:#e0aa20;
 background:linear-gradient(110deg,#322b1b,#202729 76%);box-shadow:inset 0 1px #5b4b21,0 0 13px rgba(255,208,70,.12)}
.command-access-bolt{position:absolute;left:13px;top:14px;width:23px;height:23px;transform:rotate(45deg);background:#25292a;border:2px solid #697174;border-radius:4px}
.command-access-bolt:after{content:'';position:absolute;left:7px;top:7px;width:5px;height:5px;background:#92999a;border-radius:50%}
.command-access-option.selected .command-access-bolt{background:#ffd046;border-color:#17191a;box-shadow:0 0 0 2px #9d7415,0 0 9px rgba(255,208,70,.35)}
.command-access-option.selected .command-access-bolt:after{background:#33270b}
.command-access-option strong{display:block;color:#f5f5ef;font:12px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.command-access-option small{display:block;margin-top:3px;color:#75cde4;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.command-access-option span:last-child{display:block;margin-top:7px;font-size:10px;line-height:1.42}
.command-everyone-warning{display:none;margin-top:10px}.command-everyone-warning.show{display:block;animation:helpCardIn .22s ease-out both}
.command-access-ack{margin-top:9px;padding:9px 11px;background:#1a1c1d;border:1px solid #8d3928;border-radius:3px}
.command-access-ack label{display:flex;align-items:center;color:#ffd2c5;font-size:10px;line-height:1.4;cursor:pointer}
.command-access-ack input{position:absolute;left:-9999px}
.command-access-box{position:relative;width:20px;height:20px;flex:0 0 20px;margin-right:9px;background:#0e1011;border:2px solid #77625d;border-radius:3px}
.command-access-ack input:checked+.command-access-box{border-color:#ff6a3b;background:#8f2415;box-shadow:0 0 8px rgba(255,82,43,.4)}
.command-access-ack input:checked+.command-access-box:after{content:'\2713';position:absolute;left:3px;top:-1px;color:#fff4d8;font:bold 15px/20px Arial}
.developer-command-modal .hotfix-confirm:disabled{cursor:not-allowed;color:#8d8581;border-color:#5d5552;background:#353535;box-shadow:inset 0 1px #555,0 3px 0 #171717;text-shadow:none;opacity:.65}
.developer-command-modal .hotfix-confirm:disabled:before,.developer-command-modal .hotfix-confirm:disabled span{display:none}
.stack-size-modal{z-index:178;background:radial-gradient(circle at 50% 38%,rgba(32,112,133,.3),rgba(4,6,7,.95) 67%)}
.stack-size-modal .hotfix-dialog{width:720px;border-color:#69c8df;box-shadow:inset 0 0 0 2px #244d57,0 22px 72px #000,0 0 25px rgba(87,198,224,.14)}
.stack-size-modal .hotfix-hazard{position:relative;overflow:hidden;background:#151b1d;animation:none}
.stack-size-modal .hotfix-hazard:before{content:'';position:absolute;left:-70px;top:0;width:calc(100% + 140px);height:13px;
 background:repeating-linear-gradient(135deg,#65c7df 0,#65c7df 17px,#1a1d1e 17px,#1a1d1e 34px);animation:stackHazardFlow 1.3s steps(24,end) infinite}
.stack-size-modal .hotfix-head{background:linear-gradient(100deg,#173741,#292c2d 60%,#403515)}
.stack-size-modal .hotfix-title strong{color:#f3f7f4}.stack-size-modal .hotfix-title span{color:#78d2e7}
.stack-size-emblem{position:relative;width:47px;height:47px;flex:0 0 47px;margin-right:16px;box-sizing:border-box}
.stack-size-emblem:before{content:'';position:absolute;left:50%;top:50%;width:32px;height:32px;margin:-16px 0 0 -16px;box-sizing:border-box;
 transform:rotate(45deg);background:#172428;border:3px solid #67cbe2;border-radius:5px;box-shadow:0 0 0 2px #0b1011,0 0 15px rgba(93,205,231,.32);animation:stackEmblemPulse 1.55s ease-in-out infinite}
.stack-size-emblem span,.stack-size-emblem i,.stack-size-emblem b{position:absolute;z-index:2;left:50%;width:22px;height:5px;margin-left:-11px;box-sizing:border-box;
 background:linear-gradient(90deg,#d89113,#ffd249);border:1px solid #fff09a;border-radius:2px;box-shadow:0 2px #68480c;transform-origin:center}
.stack-size-emblem span{top:12px}.stack-size-emblem i{top:21px}.stack-size-emblem b{top:30px}
.stack-size-intro{display:flex;align-items:center;justify-content:space-between;margin-bottom:10px;color:#c9cfce;font-size:11px;line-height:1.45}
.stack-size-intro b{flex:0 0 auto;margin-left:14px;padding:5px 8px;color:#82d9eb;background:#16272c;border:1px solid #3e6872;border-radius:3px;
 font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.stack-size-global{position:relative;display:flex;align-items:center;min-height:58px;box-sizing:border-box;margin-bottom:10px;padding:10px 12px 10px 14px;background:linear-gradient(100deg,#1a2528,#1b1e1f 70%);
 border:2px solid #537c86;border-radius:4px 15px 4px 15px;box-shadow:inset 0 1px #35515a,inset 0 -4px 9px #101314}
.stack-size-global:before{content:'';position:absolute;left:0;top:10px;bottom:10px;width:5px;background:#65c8e0;box-shadow:0 0 8px rgba(101,200,224,.5)}
.stack-size-global-copy{min-width:0;flex:1;padding:0 238px 0 7px}.stack-size-global-copy strong{display:block;color:#f3f5f1;font:13px Shentox,""Arial Black"",sans-serif;letter-spacing:.65px}
.stack-size-global-copy span{display:block;margin-top:4px;color:#9aa7a8;font-size:9px;line-height:1.35}
.stack-size-mix{display:none;position:absolute;right:151px;top:50%;margin-top:-12px;padding:5px 8px;color:#ffd65a;background:#302819;border:1px solid #8b6a19;border-radius:3px;
 font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}.stack-size-mix.show{display:block;animation:stackMixWake .22s ease-out both}
.stack-size-grid{display:flex;flex-wrap:wrap;margin:0 -5px}.stack-size-module{position:relative;display:flex;align-items:center;box-sizing:border-box;width:calc(50% - 10px);min-height:88px;margin:0 5px 10px;padding:12px 151px 12px 17px;
 background:#191d1e;border:1px solid #4b5456;border-left:5px solid #758184;border-radius:3px 12px 3px 12px;box-shadow:inset 0 1px #303536,inset 0 -4px 7px #101212}
.stack-size-module.blocks{border-left-color:#79c9ed}.stack-size-module.interactives{border-left-color:#ff7b36}.stack-size-module.parts{border-left-color:#8dca55}.stack-size-module.consumables{border-left-color:#e96db9}
.stack-size-module-head{display:flex;min-width:0;flex:1 1 auto;align-items:flex-start;margin:0}.stack-size-module-head>div{min-width:0}.stack-size-module-head strong{display:block;color:#f0f2ee;font:11px/1.15 Shentox,""Arial Black"",sans-serif;letter-spacing:.65px}
.stack-size-module-head span{display:block;margin-top:5px;color:#879193;font-size:8px;line-height:1.35}.stack-size-type-dot{position:absolute;right:10px;top:10px;width:9px;height:9px;border-radius:50%;background:#778184;box-shadow:0 0 0 2px #0c0e0f}
.blocks .stack-size-type-dot{background:#79c9ed}.interactives .stack-size-type-dot{background:#ff7b36}.parts .stack-size-type-dot{background:#8dca55}.consumables .stack-size-type-dot{background:#e96db9}
.stack-stepper{display:flex;width:133px;min-width:133px;flex:0 0 133px;align-items:center;justify-content:flex-end}.stack-step-button{position:relative;display:block;box-sizing:border-box;width:34px;height:31px;flex:0 0 34px;padding:0;color:#f7e49e;background:linear-gradient(#34393a,#222627);
 border:2px solid #62696a;border-radius:4px 9px 4px 9px;box-shadow:inset 0 1px #717879,0 3px 0 #0b0c0c;cursor:pointer;outline:none;font-size:0}
.stack-step-button:before,.stack-step-button:after{content:'';position:absolute;left:50%;top:50%;width:12px;height:3px;margin:-1px 0 0 -6px;background:currentColor;border-radius:2px;box-shadow:0 1px #42340a}.stack-step-button[id$='Plus']:after{transform:rotate(90deg)}
.stack-step-button:hover,.stack-step-button:focus{color:#fff6bb;border-color:#e0ad26;background:linear-gradient(#4a432a,#2c2b22);box-shadow:inset 0 1px #8c7950,0 3px 0 #0b0c0c,0 0 8px rgba(255,208,70,.2)}
.stack-step-button:active{top:2px;box-shadow:inset 0 1px #8c7950,0 1px 0 #0b0c0c}.stack-step-button:disabled{cursor:not-allowed;opacity:.38;top:0;box-shadow:inset 0 1px #555,0 3px 0 #0b0c0c}
.stack-value-shell{display:flex;align-items:center;box-sizing:border-box;width:53px;height:29px;flex:0 0 53px;margin:0 6px;padding:0 4px;background:#0e1112;border:2px solid #4e5a5d;border-radius:3px;
 box-shadow:inset 0 3px 7px #050606;transition:border-color .15s,box-shadow .15s}.stack-value-shell:focus-within{border-color:#6dcde3;box-shadow:inset 0 3px 7px #050606,0 0 7px rgba(103,204,227,.25)}
.stack-value-shell.pulse{animation:stackValuePulse .25s ease-out}.stack-value-input{display:block;box-sizing:border-box;width:28px;height:25px;flex:1 1 28px;padding:1px 0 0;color:#fff1a0;background:transparent;border:0;outline:0;
 font:13px/25px Shentox,""Arial Black"",sans-serif;text-align:right}.stack-value-input:focus{color:#fff8c4;text-shadow:0 0 7px rgba(255,208,70,.45)}.stack-value-unit{display:block;width:10px;flex:0 0 10px;margin:0;color:#75d1e5;font:8px/25px Shentox,""Arial Black"",sans-serif;text-align:center}
.stack-size-global>.stack-stepper,.stack-size-module>.stack-stepper{position:absolute;right:30px;top:50%;margin-top:-16px}
.stack-config-notice{position:relative;padding:8px 10px 8px 31px;color:#f3d880;background:#302918;border:1px solid #7e641d;border-radius:3px;
 font:9px/1.4 Shentox,""Arial Narrow"",sans-serif;letter-spacing:.35px}.stack-config-notice:before{content:'i';position:absolute;left:9px;top:7px;width:15px;height:15px;color:#28210d;background:#ffd046;border-radius:50%;font:bold 10px/15px Arial;text-align:center}
.stack-size-status{margin-top:9px;padding:7px 9px;color:#91a2a5;background:#181d1f;border:1px solid #3c4b4f;border-radius:3px;font-size:9px;line-height:1.4}.stack-size-status.good{color:#afe7d9;border-color:#3f7b6d;background:#183029}.stack-size-status.bad{color:#ffc0ad;border-color:#9b412d;background:#351915}
.stack-size-modal .hotfix-foot-note{max-width:240px}.stack-size-modal .hotfix-buttons .btn{min-width:95px}.stack-size-save{min-width:175px!important;color:#2c250c;border-color:#ffe072;
 background:linear-gradient(#fff08a,#ffd046 58%,#d99a14);box-shadow:inset 0 2px #fff9c4,0 3px 0 #76540d;text-shadow:0 1px rgba(255,255,255,.45)}
.stack-size-save:hover{border-color:#fff5af;background:linear-gradient(#fff6ad,#ffda55 58%,#e9a51b)}.stack-size-save:disabled{cursor:not-allowed;color:#777d7c;border-color:#505657;background:#323637;box-shadow:inset 0 1px #4c5253,0 3px 0 #131515;text-shadow:none;opacity:.65}
.stack-discard-modal{z-index:188;background:rgba(3,4,4,.82)}.stack-discard-modal .hotfix-dialog{width:505px;border-color:#e1a624;box-shadow:inset 0 0 0 2px #58400d,0 22px 70px #000}
.stack-discard-modal .hotfix-head{background:linear-gradient(90deg,#413312,#292b2c 68%)}.stack-discard-modal .hotfix-title strong{color:#ffd65a}.stack-discard-modal .hotfix-confirm{min-width:180px}
.stack-discard-modal .hotfix-alert:before{background:#37290c;border-color:#ffd046;animation:none}.stack-discard-modal .hotfix-alert span:before{top:6px;height:12px}.stack-discard-modal .hotfix-alert span:after{top:21px}
#stackSizeDangerModal .hotfix-dialog{width:640px}
#stackSizeDangerModal .cannon-danger-ack{border-color:#78611e;background:#1c1b15;box-shadow:inset 0 1px rgba(255,221,91,.05)}
#stackSizeDangerModal .cannon-danger-ack label{color:#f0e5bf;font:10px/1.45 Shentox,""Arial Narrow"",sans-serif;letter-spacing:.25px}
#stackSizeDangerModal .cannon-danger-box{border-color:#8d7837}
#stackSizeDangerModal .cannon-danger-ack input:checked+.cannon-danger-box{border-color:#ffd046;background:#6d5410;box-shadow:inset 0 1px #b89323,0 0 9px rgba(255,208,70,.38)}
#stackSizeDangerModal .hotfix-confirm:disabled{cursor:not-allowed;color:#8d8581;border-color:#5d5552;background:#353535;box-shadow:inset 0 1px #555,0 3px 0 #171717;text-shadow:none;opacity:.65}
@media(max-width:760px){.stack-size-modal .hotfix-dialog{width:650px}.stack-size-grid{display:block;margin:0}.stack-size-module{width:100%;margin:0 0 7px}.stack-size-global{padding:10px 11px}.stack-size-intro b{display:none}}
.cannon-danger-modal{z-index:180}
.cannon-danger-modal .hotfix-dialog{width:690px;border-color:#ff4f2c;box-shadow:inset 0 0 0 2px #681d12,0 22px 75px #000,0 0 30px rgba(255,64,30,.18)}
.cannon-danger-modal .hotfix-title strong{color:#ff7654}
.cannon-danger-modal .hotfix-checks{counter-reset:safety-step}
.cannon-danger-modal .hotfix-checks li{counter-increment:safety-step}
.cannon-danger-modal .hotfix-checks li:before{content:counter(safety-step);color:#ffb055;font:10px Shentox,""Arial Black"",sans-serif}
.cannon-danger-ack{margin-top:11px;padding:10px 12px;background:#1b1d1e;border:1px solid #626768;border-radius:3px}
.cannon-danger-ack label{display:flex;align-items:center;color:#e4e6e2;font-size:10px;line-height:1.45;cursor:pointer}
.cannon-danger-ack input{position:absolute;left:-9999px}
.cannon-danger-box{position:relative;width:21px;height:21px;flex:0 0 21px;margin-right:10px;background:#0f1112;border:2px solid #6f7576;border-radius:3px;
 box-shadow:inset 0 2px 5px #000}
.cannon-danger-ack input:checked+.cannon-danger-box{border-color:#ff6a3b;background:#8f2415;box-shadow:inset 0 1px #db5f44,0 0 9px rgba(255,82,43,.42)}
.cannon-danger-ack input:checked+.cannon-danger-box:after{content:'\2713';position:absolute;left:3px;top:-1px;color:#fff4d8;font:bold 16px/21px Arial}
.cannon-danger-modal .hotfix-confirm:disabled{cursor:not-allowed;color:#8d8581;border-color:#5d5552;background:#353535;box-shadow:inset 0 1px #555,0 3px 0 #171717;text-shadow:none;opacity:.65}
.cannon-danger-modal .hotfix-confirm:disabled:before,.cannon-danger-modal .hotfix-confirm:disabled span{display:none}
.gameplay-batch-modal{z-index:195}.gameplay-batch-modal .hotfix-dialog{width:700px;border-color:#d9a31d;box-shadow:inset 0 0 0 2px #59450f,0 24px 75px #000}
.gameplay-batch-modal .hotfix-head{background:linear-gradient(95deg,#413515,#292c2d 58%,#18343c)}.gameplay-batch-modal .hotfix-title strong{color:#ffd046}
.gameplay-batch-stats{display:flex;margin:0 -4px 10px}.gameplay-batch-stat{flex:1;margin:0 4px;padding:9px 10px;background:#171a1b;border:1px solid #485254;border-radius:3px 9px 3px 9px}
.gameplay-batch-stat b{display:block;color:#7ed5e9;font:7px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}.gameplay-batch-stat strong{display:block;margin-top:4px;color:#f4f4ed;font:18px Shentox,""Arial Black"",sans-serif}
.gameplay-batch-list{max-height:176px;margin-top:10px;padding-right:15px;overflow-y:auto;background:#171a1b;border:1px solid #454c4e}
.gameplay-batch-line{display:flex;align-items:flex-start;padding:8px 10px;border-bottom:1px solid #34393a}.gameplay-batch-line:last-child{border-bottom:0}
.gameplay-batch-line b{width:126px;flex:0 0 126px;color:#ffd046;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.4px}.gameplay-batch-line span{flex:1;color:#adb5b4;font-size:9px;line-height:1.35}
.gameplay-batch-manual{margin-top:10px;padding:9px 11px;color:#8bd7e9;background:#19272b;border:1px solid #426d77;border-radius:3px;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.45px}
.gameplay-batch-modal .hotfix-confirm{min-width:262px;font-size:9px}.gameplay-batch-danger .hotfix-dialog{border-color:#f05331;box-shadow:inset 0 0 0 2px #651c12,0 24px 75px #000}
.gameplay-batch-danger .hotfix-head{background:linear-gradient(90deg,#481b14,#292b2c 60%)}.gameplay-batch-danger .hotfix-title strong{color:#ff7654}
.gameplay-batch-risk{margin:0;padding:0;list-style:none;background:#181a1b;border:1px solid #55413c}.gameplay-batch-risk li{padding:8px 11px;border-bottom:1px solid #3c3533;color:#ffd2c4;font-size:10px}.gameplay-batch-risk li:last-child{border-bottom:0}
.gameplay-batch-risk li:before{content:'!';display:inline-block;width:15px;height:15px;margin-right:8px;color:#fff1d9;text-align:center;font:bold 10px/15px Arial;background:#b93621;border-radius:50%}
.gameplay-batch-result .hotfix-dialog{width:760px}.gameplay-batch-result .gameplay-batch-list{max-height:285px}.gameplay-batch-result .gameplay-batch-line b{width:118px;flex-basis:118px}
.gameplay-batch-line.good b{color:#76d7b5}.gameplay-batch-line.skip b{color:#ffd046}.gameplay-batch-line.bad b{color:#ff7654}.gameplay-batch-line.idle b{color:#8d9697}
.gameplay-batch-result .hotfix-foot{justify-content:flex-end}

.onboard-modal,.help-modal{display:none;position:fixed;z-index:130;left:0;right:0;top:0;bottom:0;padding:22px;
 align-items:center;justify-content:center;background:radial-gradient(circle at 50% 35%,rgba(44,109,130,.25),rgba(5,6,7,.94) 68%)}
.onboard-modal.show,.help-modal.show{display:flex;animation:hotfixBackdrop .22s ease-out both}
.onboard-dialog{position:relative;width:590px;max-width:100%;overflow:hidden;background:#24282a;border:2px solid #ffd046;
 border-radius:9px 24px 9px 24px;box-shadow:inset 0 0 0 2px #574613,0 24px 75px #000;
 animation:helpDeploy .38s cubic-bezier(.14,.83,.25,1) both}
.onboard-hazard,.help-hazard{height:12px;border-bottom:2px solid #080909;background-size:51px 51px;
 background-image:repeating-linear-gradient(135deg,#ffd046 0,#ffd046 18px,#1a1c1d 18px,#1a1c1d 36px);animation:hazardMove 1.4s linear infinite}
.onboard-main{display:flex;align-items:center;padding:24px 27px 20px;background:linear-gradient(115deg,#20333a,#252829 52%,#342d1e)}
.onboard-mark{position:relative;width:82px;height:82px;flex:0 0 82px;margin-right:24px}
.onboard-mark:before{content:'';position:absolute;left:17px;top:17px;width:48px;height:48px;box-sizing:border-box;
 transform:rotate(45deg);border:4px solid #ffd046;border-radius:8px;background:#26291f;
 box-shadow:0 0 0 3px #101112,0 0 25px rgba(255,208,70,.35);animation:onboardMark 2s ease-in-out infinite}
.onboard-mark span{position:absolute;left:17px;top:17px;width:48px;height:48px;color:#ffd046;text-align:center;
 font:bold 29px/48px Arial;text-shadow:0 2px #000;animation:onboardQuestion 2s ease-in-out infinite}
.onboard-copy{min-width:0}.onboard-kicker{color:#7cd7ee;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.4px}
.onboard-copy h2{margin:5px 0 8px;color:#fff;font:21px/1.1 Shentox,""Arial Black"",sans-serif;letter-spacing:.8px}
.onboard-copy p{margin:0;color:#c3c8c7;font-size:12px;line-height:1.58}
.onboard-preview{display:flex;padding:14px 19px;background:#191b1c;border-top:1px solid #45494a;border-bottom:1px solid #090a0a}
.onboard-preview div{flex:1;position:relative;padding:6px 9px 6px 29px;color:#aeb4b3;font-size:10px;line-height:1.35}
.onboard-preview div:before{content:'✓';position:absolute;left:7px;top:5px;color:#ffd046;font:bold 13px Arial}
.onboard-actions{display:flex;align-items:center;justify-content:space-between;padding:14px 19px 17px;background:#222526}
.onboard-actions p{max-width:265px;margin:0;color:#858b8b;font-size:10px;line-height:1.45}.onboard-actions .btn+.btn{margin-left:8px}

.help-modal{z-index:135}.help-dialog{position:relative;width:790px;height:680px;max-width:100%;max-height:calc(100% - 6px);display:flex;flex-direction:column;
 overflow:hidden;background:#222628;border:2px solid #5e9aae;border-radius:8px 23px 8px 23px;
 box-shadow:inset 0 0 0 2px #183c48,0 25px 80px #000;animation:helpDeploy .34s cubic-bezier(.14,.83,.25,1) both}
.help-hazard{flex:0 0 12px;background-image:repeating-linear-gradient(135deg,#58b9d5 0,#58b9d5 18px,#17282e 18px,#17282e 36px)}
.help-head{display:flex;align-items:center;padding:15px 19px;background:linear-gradient(90deg,#173642,#25292a 58%);border-bottom:1px solid #080909}
.help-emblem{width:39px;height:39px;flex:0 0 39px;margin-right:14px;color:#17282e;background:#73d2ec;border:3px solid #172024;
 border-radius:50%;font:bold 23px/33px Arial;text-align:center;box-shadow:0 0 0 2px #4b91a5,0 0 16px rgba(82,190,222,.3)}
.help-heading{min-width:0;flex:1}.help-heading strong{display:block;color:#fff;font:16px Shentox,""Arial Black"",sans-serif;letter-spacing:.75px}
.help-heading span{display:block;margin-top:4px;color:#8fc6d5;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.help-close{width:35px;height:35px;padding:0;color:#abb2b2;background:#242829;border:1px solid #596061;border-radius:8px;cursor:pointer;font:bold 18px Arial}
.help-close:hover{color:#fff;background:#a93624;border-color:#ff7654}
.help-body{flex:1;min-height:0;overflow-y:auto;padding:15px 30px 18px 17px;background:#191c1d}
.help-quick{display:flex;margin:0 -4px 11px}.help-step{flex:1;margin:4px;padding:10px 9px;background:#203039;border:1px solid #386a79;
 border-radius:3px 11px 3px 11px;animation:helpCardIn .35s ease-out both}
.help-step:nth-child(2){animation-delay:.04s}.help-step:nth-child(3){animation-delay:.08s}.help-step:nth-child(4){animation-delay:.12s}
.help-step b{display:block;color:#7cd7ee;font:15px Shentox,""Arial Black"",sans-serif}.help-step span{display:block;margin-top:4px;color:#c2c7c6;font-size:10px;line-height:1.4}
.help-section{margin-top:11px;border:1px solid #414849;background:#222526;border-radius:4px 13px 4px 13px;overflow:hidden;
 animation:helpCardIn .35s ease-out both}
.help-section-title{padding:8px 11px;color:#ffd046;background:#292d2e;border-left:4px solid #ffd046;
 font:11px Shentox,""Arial Black"",sans-serif;letter-spacing:.7px}
.help-grid{display:flex;flex-wrap:wrap;padding:5px}.help-item{width:50%;padding:6px 8px 7px}
.help-item b{display:block;margin-bottom:3px;color:#f3f4ef;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.35px}
.help-item p{margin:0;color:#aeb4b3;font-size:10px;line-height:1.5}.help-item p strong{color:#ffd046}
.help-danger{margin:10px 8px 8px;padding:9px 11px;color:#ffd0c2;background:#391813;border:1px solid #9f3725;border-radius:4px;
 font-size:10px;line-height:1.5}.help-danger b{color:#ff7654;font-family:Shentox,""Arial Black"",sans-serif}
.help-foot{flex:0 0 auto;display:flex;align-items:center;justify-content:space-between;padding:12px 17px 15px;background:#25292a;border-top:1px solid #4a4e4f}
.help-status{max-width:255px;color:#8da4aa;font-size:10px;line-height:1.4}.help-status.good{color:#8bd8c6}.help-buttons{display:flex}.help-buttons .btn+.btn{margin-left:8px}

.secret-mods-layer{display:none;position:fixed;z-index:99;left:0;right:0;top:38px;bottom:0;overflow:hidden;
 color:#f4f4ef;background:#111516;
 background-image:linear-gradient(rgba(69,141,160,.045) 1px,transparent 1px),linear-gradient(90deg,rgba(69,141,160,.045) 1px,transparent 1px),radial-gradient(circle at 76% -40px,rgba(40,119,140,.22),transparent 460px);
 background-size:30px 30px,30px 30px,auto}
.secret-mods-layer.show{display:block;animation:patchBayPageIn .24s cubic-bezier(.18,.82,.3,1) both}
.secret-mods-panel{position:absolute;left:0;right:0;top:0;bottom:0;overflow:hidden;display:flex;flex-direction:column;color:#f4f4ef;background:transparent}
.secret-mods-hazard{position:relative;height:11px;flex:0 0 11px;overflow:hidden;border-bottom:2px solid #080909;background:#1a1c1d}
.secret-mods-hazard:before{content:'';position:absolute;left:-72px;top:0;width:calc(100% + 144px);height:11px;
 background-size:42px 42px;background-image:repeating-linear-gradient(135deg,#ffd046 0,#ffd046 15px,#1a1c1d 15px,#1a1c1d 30px);
 animation:secretHazardFlow 1.2s steps(24,end) infinite}
.secret-mods-head{display:flex;flex:0 0 72px;align-items:center;padding:10px 22px;background:linear-gradient(100deg,#2d2a1d,#242829 50%,#16323b);
 border-bottom:1px solid #080909;box-shadow:0 5px 18px rgba(0,0,0,.48)}
.secret-mods-mark{position:relative;width:46px;height:46px;flex:0 0 46px;margin-right:14px}
.secret-mods-mark svg{display:block;width:46px;height:46px;overflow:visible;transform-origin:50% 50%;
 animation:secretMarkSignal 2.2s ease-in-out infinite}
.secret-mods-mark-shadow{fill:#090a0a;stroke:#090a0a;stroke-width:6;stroke-linejoin:round}
.secret-mods-mark-rim{fill:#d99f17;stroke:#121415;stroke-width:3;stroke-linejoin:round}
.secret-mods-mark-face{fill:#ffd046;stroke:#fff09a;stroke-width:1.5;stroke-linejoin:round}
.secret-mods-letter-highlight{fill:#fff3a2;opacity:.65}
.secret-mods-letter-face{fill:#252719}
.secret-mods-heading{flex:1;min-width:0}.secret-mods-heading strong{display:block;color:#fff;
 font:19px Shentox,""Arial Black"",sans-serif;letter-spacing:1px}
.secret-mods-heading span{display:block;margin-top:3px;color:#79cfe6;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.25px}
.secret-head-count{margin-right:14px;padding:8px 11px;color:#d3e6e9;background:#192224;border:1px solid #45616a;border-radius:3px 10px 3px 10px;
 font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.75px;white-space:nowrap}
.secret-mods-close{height:34px;padding:0 13px;color:#c7d0d1;background:#202526;border:1px solid #5c6769;
 border-radius:4px 10px 4px 10px;cursor:pointer;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.secret-mods-close:before{content:'\2190';margin-right:7px;color:#ffd046;font:bold 13px Arial}
.secret-mods-close:hover{color:#fff;background:#304249;border-color:#72cce5}
.secret-mods-body{display:flex;flex:1;min-height:0;flex-direction:column;padding:12px 18px 14px;background:linear-gradient(180deg,rgba(27,30,31,.93),rgba(17,20,21,.97))}
.secret-mods-warning{position:relative;flex:0 0 auto;margin-bottom:10px;padding:8px 12px 8px 36px;color:#d5bf77;background:#302b1e;
 border:1px solid #75601e;border-radius:3px;font-size:10px;line-height:1.45}
.secret-mods-warning:before{content:'!';position:absolute;left:10px;top:7px;width:15px;height:15px;color:#28220e;
 background:#ffd046;border-radius:50%;font:bold 11px/15px Arial;text-align:center}
.secret-workspace{display:flex;flex:1;min-height:0}
.secret-sidebar{display:flex;width:218px;flex:0 0 218px;min-height:0;flex-direction:column;margin-right:12px;padding:10px;background:#181c1d;border:1px solid #3d484a;
 border-radius:4px 14px 4px 14px;box-shadow:inset 0 1px #2d3334}
.secret-side-label{margin:2px 2px 7px;color:#6fcbe3;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1px}
.secret-mod-row{display:flex;align-items:center;min-height:82px;padding:11px 12px;background:#22282a;border:1px solid #4a5558;
 border-radius:4px 13px 4px 13px;box-shadow:inset 0 1px #333a3c;transition:border-color .2s,background .2s}
.secret-mod-row.enabled{border-color:#b88a1c;background:linear-gradient(90deg,#302b1d,#22282a 70%)}
.secret-mod-row.locked{opacity:.48}
.secret-mod-row.config-only{border-color:#456975;background:linear-gradient(90deg,#1d2c31,#22282a 72%);box-shadow:inset 0 1px #36525b}
.secret-mod-row.config-only .secret-mod-copy em{color:#8fd8e9;border-color:#47717c;background:#17272c}
.secret-mod-copy{flex:1;min-width:0;padding-right:13px}.secret-mod-copy strong{display:block;color:#f4f4ef;
 font:12px Shentox,""Arial Black"",sans-serif;letter-spacing:.55px}
.secret-mod-copy span{display:block;margin-top:5px;color:#9fa6a6;font-size:10px;line-height:1.42}
.secret-mod-copy em{display:inline-block;margin-top:7px;padding:3px 6px;color:#8f999b;background:#171a1b;border:1px solid #43494a;
 border-radius:3px;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.75px;font-style:normal}
.secret-mod-row.enabled .secret-mod-copy em{color:#ffe17a;border-color:#96701a;background:#292417}
.secret-compat-reason{display:none!important;margin-top:5px!important;color:#e4a28f!important;font-size:9px!important;line-height:1.38!important}
.secret-compat-reason.show{display:block!important}
.secret-mod-actions{display:flex;box-sizing:border-box;width:68px;min-width:68px;max-width:68px;flex:0 0 68px;flex-direction:column;align-items:stretch}
.secret-mod-actions .secret-switch{width:68px;min-width:68px;max-width:68px;flex:0 0 34px;align-self:center}
.secret-mod-options{box-sizing:border-box;width:68px;min-width:68px;max-width:68px;height:23px;margin-bottom:6px;padding:0;color:#84cfe2;background:#182125;border:1px solid #47636a;border-radius:3px 8px 3px 8px;
 cursor:pointer;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.55px}
.secret-mod-options:hover{color:#e8f9fd;background:#24404a;border-color:#73cde5}.secret-mod-options:disabled{cursor:not-allowed;opacity:.45}
.secret-master-row{flex:0 0 auto;min-height:72px;margin-bottom:9px;padding:9px 10px;background:#25291f;border-color:#75601e}
.secret-master-row .secret-mod-copy{padding-right:7px}.secret-master-row .secret-mod-copy span{font-size:9px}
.secret-category-nav{position:relative;display:flex;min-height:94px;flex:1 1 auto;flex-direction:column;overflow-x:hidden;overflow-y:auto;
 padding:1px 16px 2px 1px}
.secret-category+.secret-category{margin-top:3px}
.secret-category{position:relative;min-width:0;height:29px;min-height:29px;flex:0 0 29px;padding:0 9px 0 27px;text-align:left;white-space:nowrap;color:#9ea8a9;background:linear-gradient(90deg,#202526,#1c2122);border:1px solid #394446;border-radius:3px 8px 3px 8px;
 cursor:pointer;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.6px;transition:color .14s,border-color .14s,background .14s,transform .14s}
.secret-category:first-child{margin-bottom:3px;border-color:#536063;background:linear-gradient(90deg,#263033,#202627)}
.secret-category:before{content:'';position:absolute;left:10px;top:9px;width:7px;height:7px;transform:rotate(45deg);background:#596466;border:1px solid #111}
.secret-category:after{content:'';position:absolute;left:0;top:5px;bottom:5px;width:3px;background:transparent;box-shadow:none}
.secret-category:hover{color:#fff;border-color:#5f7b82;background:linear-gradient(90deg,#2a3538,#222a2c);transform:translateX(1px)}.secret-category.active{color:#202316;border-color:#ffdd69;background:linear-gradient(#ffe478,#f0b51e)}
.secret-category.active:after{background:#fff1a2;box-shadow:0 0 7px #ffd046}
.secret-category.active:before{background:#283236;border-color:#111}
.secret-side-spacer{flex:0 0 7px;min-height:7px}
.secret-side-note{display:flex;flex:0 0 auto;align-items:center;padding:7px 8px;color:#789197;background:#192124;border:1px solid #45575d;border-radius:3px 9px 3px 9px;font-size:8px;line-height:1.3}
.secret-side-note:before{content:'';width:9px;height:9px;flex:0 0 9px;margin:0 9px 0 2px;transform:rotate(45deg);background:#ffd046;border:2px solid #171a1b;box-shadow:0 0 0 1px #8a6817}
.secret-side-note b{display:block;margin:0 0 2px;color:#72cce5;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.65px}.secret-side-note span{display:block;color:#81969b;white-space:nowrap}
.secret-catalog{display:flex;flex:1;min-width:0;min-height:0;flex-direction:column;padding:11px 12px;background:#181c1d;border:1px solid #3d484a;border-radius:4px 14px 4px 14px;box-shadow:inset 0 1px #2d3334}
.secret-mods-catalog-head{display:flex;flex:0 0 auto;align-items:center;justify-content:space-between;padding:0 1px 9px;border-bottom:1px solid #3b4446}
.secret-mods-catalog-label b{display:block;color:#73cee6;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.9px}
.secret-mods-catalog-label span{display:block;margin-top:3px;color:#858f91;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.65px}
.secret-catalog-tools{display:flex;align-items:center;min-width:0;margin-left:10px;gap:8px}
.secret-all-switch{position:relative;box-sizing:border-box;width:132px;min-width:132px;height:33px;padding:0 47px 0 8px;overflow:visible;cursor:pointer;
 color:#aeb5b4;text-align:left;background:linear-gradient(#24292a,#171a1b);border:1px solid #596163;border-radius:3px 9px 3px 9px;
 box-shadow:inset 0 1px #3b4142,0 2px #080909;outline:0;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}
.secret-all-switch:focus{border-color:#86d7e9;box-shadow:inset 0 1px #3b4142,0 0 0 2px rgba(114,205,229,.2)}
.secret-all-switch:disabled{cursor:not-allowed;opacity:.52}.secret-all-label{position:relative;z-index:2;white-space:nowrap}
.secret-all-track{position:absolute;right:6px;top:7px;width:38px;height:17px;overflow:hidden;background:#353b3c;border:1px solid #111415;border-radius:3px;
 box-shadow:inset 0 2px 4px #080909}.secret-all-track i{position:absolute;left:2px;top:2px;width:11px;height:11px;background:linear-gradient(#929898,#565c5d);border:1px solid #161819;border-radius:2px;transition:left .2s,background .2s,box-shadow .2s}
.secret-all-switch.mixed{color:#ffe27a;border-color:#96701a}.secret-all-switch.mixed .secret-all-track{background:repeating-linear-gradient(135deg,#926913 0,#926913 5px,#292b2c 5px,#292b2c 10px)}
.secret-all-switch.mixed .secret-all-track i{left:13px;background:linear-gradient(#fff29a,#ffd046 60%,#c9850c);box-shadow:0 0 7px rgba(255,208,70,.6)}
.secret-all-switch.on{color:#2c260d;border-color:#d8a625;background:linear-gradient(#fff18b,#ffd046 58%,#c98910);box-shadow:inset 0 1px #fff8c0,0 2px #6f4b0b}
.secret-all-switch.on .secret-all-track{background:#c58c12;box-shadow:inset 0 2px 4px #6a4707,0 0 7px rgba(255,208,70,.55)}
.secret-all-switch.on .secret-all-track i{left:24px;background:linear-gradient(#fffbd0,#fff08a 58%,#d8a21e);box-shadow:0 0 7px rgba(255,244,155,.7)}
.secret-all-switch.busy:after{content:'';position:absolute;left:-40px;top:0;width:34px;height:31px;background:linear-gradient(90deg,transparent,rgba(255,222,97,.42),transparent);transform:skewX(-18deg);animation:allModsSweep 1.05s linear infinite}
.secret-all-skipped{display:none;position:absolute;right:-5px;top:-7px;z-index:4;padding:2px 4px;color:#ffdb69;background:#3a2116;border:1px solid #b35c2a;border-radius:2px;font:7px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.35px;box-shadow:0 2px 5px #000}
.secret-all-skipped.show{display:block}
.secret-mod-search{position:relative;width:285px;height:33px;background:#111415;border:1px solid #4c5b5f;border-radius:3px 9px 3px 9px;box-shadow:inset 0 2px 5px #050606}
.secret-mod-search:before{content:'';position:absolute;left:10px;top:8px;width:9px;height:9px;border:2px solid #76cde4;border-radius:50%}
.secret-mod-search:after{content:'';position:absolute;left:20px;top:18px;width:6px;height:2px;background:#76cde4;transform:rotate(45deg)}
.secret-mod-search input{position:absolute;left:32px;right:8px;top:1px;width:calc(100% - 40px);height:27px;padding:0;color:#eef3f2;background:transparent;border:0;outline:0;
 font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.55px}
.secret-mod-search input::placeholder{color:#657174}
.secret-mods-list{position:relative;display:flex;flex-wrap:wrap;align-content:flex-start;flex:1;min-height:125px;margin-top:8px;padding:1px 18px 4px 1px;overflow-x:hidden;overflow-y:auto}
.secret-mod-card{width:calc(50% - 8px);flex:0 0 calc(50% - 8px);margin:0 8px 8px 0;animation:secretCardDock .26s ease-out both}.secret-mod-card:nth-child(2){animation-delay:.025s}.secret-mod-card:nth-child(3){animation-delay:.05s}.secret-mod-card:nth-child(4){animation-delay:.075s}.secret-mod-card:nth-child(5){animation-delay:.1s}
.secret-mod-tag{display:inline-block;margin:0 0 5px!important;color:#6fcbe3!important;font:8px Shentox,""Arial Narrow"",sans-serif!important;letter-spacing:.8px!important}
.secret-mods-empty{display:none;width:calc(100% - 10px);flex:0 0 calc(100% - 10px);margin:18px 5px;padding:28px;text-align:center;color:#758184;background:#15191a;border:1px dashed #415054;border-radius:4px;
 font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}
.secret-switch{position:relative;box-sizing:border-box;width:68px;min-width:68px;max-width:68px;height:34px;min-height:34px;max-height:34px;flex:0 0 68px;padding:0;cursor:pointer;outline:none;
 background:#151718;border:2px solid #565b5c;border-radius:7px;box-shadow:inset 0 3px 7px #060707,0 2px #080909}
.secret-switch:disabled{cursor:not-allowed;filter:alpha(opacity=55);opacity:.55}
.secret-switch-track{position:absolute;left:7px;right:7px;top:13px;height:5px;background:#4b5051;border-radius:4px;
 box-shadow:inset 0 1px #191b1c}
.secret-switch-knob{position:absolute;left:4px;top:4px;width:22px;height:22px;background:linear-gradient(#8a8f8f,#555a5b);
 border:2px solid #1a1c1d;border-radius:5px;box-shadow:inset 0 1px #bfc2c2,0 1px 3px #000;
 transition:left .24s cubic-bezier(.18,.82,.28,1),background .2s,box-shadow .2s}
.secret-switch.on{border-color:#c08e18}.secret-switch.on .secret-switch-track{background:#d69c15;box-shadow:0 0 8px rgba(255,208,70,.45)}
.secret-switch.on .secret-switch-knob{left:38px;background:linear-gradient(#fff29a,#ffd046 55%,#d68c0d);
 box-shadow:inset 0 1px #fff9cb,0 0 10px rgba(255,208,70,.6)}
.secret-mods-slots{flex:0 0 auto;margin-top:7px;padding:7px 10px;border:1px dashed #45575d;background:#192124;border-radius:3px;
 color:#78919a;font-size:9px;line-height:1.45;letter-spacing:.35px}
.secret-mods-slots b{display:inline;margin-right:7px;color:#72cce5;font:10px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.8px}
.secret-mods-feedback{display:none;flex:0 0 auto;margin-top:7px;padding:7px 10px;border:1px solid #566062;background:#202426;border-radius:3px;
 color:#aeb5b5;font-size:9px;line-height:1.45}
.secret-mods-feedback.show{display:block}.secret-mods-feedback.good{display:block;color:#a9dfd3;border-color:#3f8273;background:#1b302c}
.secret-mods-feedback.bad{display:block;color:#ffad96;border-color:#9e3e29;background:#361a15}
.secret-mods-feedback.working{display:block;color:#ffe17b;border-color:#96701a;background:#302817;animation:warningBlink 1.2s ease-in-out infinite}
.secret-mods-status{display:flex;flex:0 0 auto;align-items:center;margin-top:7px;padding:7px 3px 1px;border-top:1px solid #383d3e;
 color:#838a8a;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.75px}
.secret-mods-status i{width:7px;height:7px;margin-right:7px;background:#656b6b;border-radius:50%;box-shadow:0 0 0 2px #151718}
.secret-mods-status.on{color:#e2c15f}.secret-mods-status.on i{background:#ffd046;box-shadow:0 0 8px #ffd046}
@keyframes allModsSweep{from{left:-40px}to{left:140px}}
@media(max-width:920px){.secret-mod-search{width:205px}.secret-all-switch{width:120px;min-width:120px}}
@media(max-width:820px){.secret-sidebar{width:188px;flex-basis:188px}.secret-mod-card{width:100%;flex-basis:100%;margin-right:0}.secret-head-count{display:none}.secret-mod-search{width:165px}.secret-mods-catalog-label span{display:none}}

.tutorial{display:none;position:fixed;z-index:160;left:0;right:0;top:0;bottom:0;overflow:hidden}
.tutorial.show{display:block}.tutorial-shade{position:fixed;z-index:0;background:rgba(4,6,7,.82);pointer-events:none;
 transition:left .38s cubic-bezier(.2,.8,.2,1),top .38s cubic-bezier(.2,.8,.2,1),width .38s cubic-bezier(.2,.8,.2,1),height .38s cubic-bezier(.2,.8,.2,1)}
.tutorial-focus{position:fixed;z-index:1;border:3px solid #ffd046;border-radius:9px;
 box-sizing:border-box;box-shadow:0 0 0 2px #161819,0 0 27px rgba(255,208,70,.75);
 transition:left .38s cubic-bezier(.2,.8,.2,1),top .38s cubic-bezier(.2,.8,.2,1),width .38s cubic-bezier(.2,.8,.2,1),height .38s cubic-bezier(.2,.8,.2,1);
 pointer-events:none}
.tutorial-focus:before{content:'';position:absolute;left:5px;right:5px;top:-7px;height:4px;background:#ffd046;box-shadow:0 0 9px #ffd046;
 transform-origin:50% 50%;animation:tutorialFocusSignal 1.7s ease-in-out infinite}
.tutorial-card{position:fixed;z-index:3;width:430px;max-width:calc(100% - 28px);overflow:hidden;background:#25292a;border:2px solid #65bfd8;
 border-radius:6px 18px 6px 18px;box-shadow:inset 0 0 0 2px #193c47,0 18px 55px #000;pointer-events:auto}
.tutorial-card.enter{animation:tutorialCardIn .4s cubic-bezier(.16,.84,.28,1) both}
.tutorial-rail{position:relative;height:10px;overflow:hidden;background:#17282e;border-bottom:1px solid #080909;
 box-shadow:inset 0 1px rgba(186,241,255,.35),inset 0 -1px #0d171a}
.tutorial-rail:before{content:'';position:absolute;left:-84px;top:0;width:calc(100% + 168px);height:10px;
 background-size:42px 42px;background-image:repeating-linear-gradient(135deg,#63c6e2 0,#63c6e2 15px,#17282e 15px,#17282e 30px);
 transform:translate3d(-42px,0,0);backface-visibility:hidden;animation:tutorialRailFlow 1.25s steps(24,end) infinite;pointer-events:none}
.tutorial-rail:after{content:'';position:absolute;left:0;right:0;top:0;height:2px;background:rgba(194,243,255,.42);pointer-events:none}
.tutorial-content{padding:15px 17px 12px}.tutorial-meta{display:flex;align-items:center;margin-bottom:8px}
.tutorial-number{position:relative;width:50px;height:50px;min-width:50px;max-width:50px;flex:0 0 50px;margin-right:12px}
.tutorial-number svg{position:absolute;left:0;top:0;width:50px;height:50px;display:block;overflow:visible}
.tutorial-number-shadow{fill:#070808;stroke:#070808;stroke-width:6;stroke-linejoin:round}
.tutorial-number-mount{fill:#202324;stroke:#090a0a;stroke-width:3;stroke-linejoin:round}
.tutorial-number-rim{fill:#d49312;stroke:#ffd046;stroke-width:2.4;stroke-linejoin:round}
.tutorial-number-face{fill:url(#tutorialBadgeFaceGradient);stroke:#8b5b0c;stroke-width:1.5;stroke-linejoin:round}
.tutorial-number-inset{fill:none;stroke:#f5ba24;stroke-width:1;stroke-linejoin:round;opacity:.8}
.tutorial-number-highlight{fill:none;stroke:#fff2a0;stroke-width:1.6;stroke-linecap:square;stroke-linejoin:miter;opacity:.82}
.tutorial-number-shade{fill:none;stroke:#a86909;stroke-width:2;stroke-linecap:square;stroke-linejoin:miter;opacity:.85}
.tutorial-number-text{fill:#202318;stroke:#fff0a0;stroke-width:.35;font:bold 16px Arial;text-anchor:middle}
.tutorial-label{color:#75cde5;font:9px Shentox,""Arial Narrow"",sans-serif;letter-spacing:1.2px}.tutorial-title{margin-top:3px;color:#fff;
 font:16px Shentox,""Arial Black"",sans-serif;letter-spacing:.4px}
.tutorial-text{margin:0;color:#c5cac9;font-size:11px;line-height:1.58}.tutorial-tip{position:relative;margin-top:10px;padding:8px 9px 8px 31px;
 color:#ecd07c;background:#332d1e;border:1px solid #72571d;border-radius:3px;font-size:10px;line-height:1.45}
.tutorial-tip:before{content:'i';position:absolute;left:10px;top:8px;width:14px;height:14px;color:#302716;background:#ffd046;border-radius:50%;
 font:bold 10px/14px Arial;text-align:center}
.tutorial-progress{display:flex;margin:0 17px 12px}.tutorial-progress i{height:5px;flex:1;margin-right:4px;background:#414748;border-radius:3px}
.tutorial-progress i:last-child{margin-right:0}.tutorial-progress i.done{background:#4f9bb0}.tutorial-progress i.current{background:#ffd046;box-shadow:0 0 7px rgba(255,208,70,.55)}
.tutorial-actions{display:flex;align-items:center;justify-content:space-between;padding:11px 14px 14px;border-top:1px solid #454a4b;background:#202324}
.tutorial-actions-left{display:flex}.tutorial-actions .btn+.btn{margin-left:7px}.tutorial-next{min-width:112px}

.busy{display:none;position:fixed;top:0;right:0;bottom:0;left:0;z-index:20;background:rgba(8,9,9,.88);align-items:center;justify-content:center}
.busy.show{display:flex}.busy-card{position:relative;width:330px;padding:22px 25px 20px;background:#292c2e;border:2px solid #ffd046;
 border-radius:8px 19px 8px 19px;box-shadow:inset 0 0 0 2px #554515,0 16px 50px #000;text-align:center}
.busy-icon{width:29px;height:29px;margin:0 auto 17px;transform:rotate(45deg);background:#ffd046;border:3px solid #1c1d1e;border-radius:4px}
.busy-icon span{display:block;transform:rotate(-45deg);font:bold 15px/23px Arial;color:#272719}
.busy-card strong{font:13px Shentox,""Arial Black"",sans-serif;letter-spacing:.5px}.busy-card p{margin:6px 0 13px;color:#aeb2b2;font-size:11px}
.loading-status{display:flex;align-items:center;justify-content:space-between;margin:0 1px 5px;color:#737b7c;font:8px Shentox,""Arial Narrow"",sans-serif;letter-spacing:.7px}
.loading-status b{color:#ffd046;font:9px Shentox,""Arial Black"",sans-serif}.loading-track{height:10px;padding:2px;background:#111314;border:1px solid #050606;border-radius:4px;overflow:hidden}
.loading-fill{position:relative;height:4px;width:0;background:linear-gradient(90deg,#b66a0d,#f19d19 55%,#fff17d);
 box-shadow:0 0 7px rgba(255,208,70,.38);transition:width .16s ease-out}.loading-fill:after{content:'';position:absolute;right:0;top:-1px;width:4px;height:6px;background:#fff6a8;box-shadow:0 0 7px #ffd046}
@keyframes hazardMove{0%{background-position:0 0}100%{background-position:51px 0}}
@keyframes mainHazardFlow{0%{transform:translate3d(-51px,0,0)}100%{transform:translate3d(0,0,0)}}
@keyframes panelAssemble{0%{opacity:0;transform:translateY(-8px) scaleY(.96)}100%{opacity:1;transform:translateY(0) scaleY(1)}}
@keyframes indicatorPulse{0%,72%,100%{background:#ffd046;box-shadow:2px 0 #9c6a00}82%{background:#fff3a0;box-shadow:2px 0 #9c6a00,0 0 9px #ffd046}}
@keyframes shutterOpen{0%{opacity:0;transform:scaleY(.2)}100%{opacity:1;transform:scaleY(1)}}
@keyframes buttonSweep{0%{left:-45%}100%{left:125%}}
@keyframes bannerDrop{0%{opacity:0;transform:translateY(-5px)}100%{opacity:1;transform:translateY(0)}}
@keyframes dataBoot{0%{opacity:0;transform:translateY(7px)}100%{opacity:1;transform:translateY(0)}}
@keyframes perfCardIn{0%{opacity:0;transform:translateX(-9px)}100%{opacity:1;transform:translateX(0)}}
@keyframes raidDock{0%{opacity:0;transform:translateX(-12px)}100%{opacity:1;transform:translateX(0)}}
@keyframes meterCharge{0%{opacity:.1;transform:scaleX(.15)}100%{opacity:1;transform:scaleX(1)}}
@keyframes stateBlink{0%,78%,100%{border-color:#5c6061;color:#d6d7d4}88%{border-color:#ffd046;color:#fff5bd}}
@keyframes warningBlink{0%,70%,100%{opacity:1;text-shadow:none}82%{opacity:.45;text-shadow:0 0 7px #ffd046}}
@keyframes hotfixBackdrop{0%{opacity:0}100%{opacity:1}}
@keyframes hotfixDeploy{0%{opacity:0;transform:translateY(-17px) scale(.96)}65%{transform:translateY(2px) scale(1.005)}100%{opacity:1;transform:translateY(0) scale(1)}}
@keyframes dangerPulse{0%,100%{transform:rotate(45deg) scale(1);border-color:#ff5c35}50%{transform:rotate(45deg) scale(1.08);border-color:#ffd046;box-shadow:0 0 0 2px #170907,0 0 22px rgba(255,73,39,.65)}}
@keyframes stopFlash{0%,68%,100%{background:#d84324;box-shadow:none}82%{background:#ff6b3f;box-shadow:0 0 12px rgba(255,82,42,.75)}}
@keyframes dangerSweep{0%,52%{left:-55%}78%,100%{left:125%}}
@keyframes buttonDanger{0%,70%,100%{transform:scale(1)}82%{transform:scale(1.14);box-shadow:0 0 9px #ffd046}}
@keyframes updateDeploy{0%{opacity:0;transform:translate3d(0,-18px,0) scale(.95)}65%{transform:translate3d(0,2px,0) scale(1.004)}100%{opacity:1;transform:translate3d(0,0,0) scale(1)}}
@keyframes updateHazard{0%{transform:translate3d(-34px,0,0)}100%{transform:translate3d(0,0,0)}}
@keyframes updatePacket{0%{opacity:0;transform:translate3d(0,0,0) rotate(45deg)}18%{opacity:1}78%{opacity:1}100%{opacity:0;transform:translate3d(210px,0,0) rotate(45deg)}}
@keyframes updateScan{0%{transform:translate3d(-115%,0,0)}100%{transform:translate3d(300%,0,0)}}
@keyframes updateButtonSweep{0%,58%{transform:translate3d(0,0,0) skewX(-18deg)}82%,100%{transform:translate3d(600%,0,0) skewX(-18deg)}}
@keyframes helpDeploy{0%{opacity:0;transform:translateY(-18px) scale(.96)}68%{transform:translateY(2px) scale(1.004)}100%{opacity:1;transform:translateY(0) scale(1)}}
@keyframes helpCardIn{0%{opacity:0;transform:translateY(7px)}100%{opacity:1;transform:translateY(0)}}
@keyframes onboardMark{0%,100%{transform:rotate(45deg) scale(1)}50%{transform:rotate(45deg) scale(1.08);box-shadow:0 0 0 3px #101112,0 0 34px rgba(255,208,70,.6)}}
@keyframes onboardQuestion{0%,70%,100%{color:#ffd046;transform:scale(1)}82%{color:#fff3a0;transform:scale(1.1)}}
@keyframes tutorialFocusSignal{0%,100%{opacity:.7;transform:scaleX(.68)}50%{opacity:1;transform:scaleX(1)}}
@keyframes tutorialCardIn{0%{opacity:0;transform:translate3d(-18px,12px,0) scale(.94)}68%{opacity:1;transform:translate3d(3px,-1px,0) scale(1.012)}100%{opacity:1;transform:translate3d(0,0,0) scale(1)}}
@keyframes tutorialRailFlow{0%{transform:translate3d(-42px,0,0)}100%{transform:translate3d(0,0,0)}}
@keyframes secretBackdropWake{0%{opacity:0}100%{opacity:1}}
@keyframes secretPanelDeploy{0%{opacity:0;transform:translate3d(-28px,-24px,0) scale(.78) rotate(-2deg)}58%{opacity:1;transform:translate3d(4px,3px,0) scale(1.015) rotate(.25deg)}78%{transform:translate3d(-2px,0,0) scale(.996)}100%{opacity:1;transform:translate3d(0,0,0) scale(1) rotate(0)}}
@keyframes secretHazardFlow{0%{transform:translate3d(-42px,0,0)}100%{transform:translate3d(0,0,0)}}
@keyframes secretMarkSignal{0%,72%,100%{transform:scale(1);opacity:1}82%{transform:scale(1.07);opacity:.88}}
@keyframes secretEmblemUnlock{0%{transform:rotate(45deg) scale(1)}45%{transform:rotate(135deg) scale(1.12);box-shadow:0 0 0 1px #ffd13b,0 0 15px #ffd046}100%{transform:rotate(45deg) scale(1)}}
@keyframes secretCardDock{0%{opacity:0;transform:translate3d(-10px,0,0)}100%{opacity:1;transform:translate3d(0,0,0)}}
@keyframes dropDock{0%{opacity:0;transform:translate3d(0,9px,0) scale(.985)}100%{opacity:1;transform:translate3d(0,0,0) scale(1)}}
@keyframes stackHazardFlow{0%{transform:translate3d(-34px,0,0)}100%{transform:translate3d(0,0,0)}}
@keyframes stackEmblemPulse{0%,100%{transform:rotate(45deg) scale(1);border-color:#67cbe2;box-shadow:0 0 0 2px #0b1011,0 0 12px rgba(93,205,231,.25)}50%{transform:rotate(45deg) scale(1.08);border-color:#a7efff;box-shadow:0 0 0 2px #0b1011,0 0 21px rgba(93,205,231,.58)}}
@keyframes stackValuePulse{0%{border-color:#fff1a0;box-shadow:inset 0 3px 7px #050606,0 0 13px rgba(255,208,70,.58)}100%{border-color:#4e5a5d;box-shadow:inset 0 3px 7px #050606}}
@keyframes stackMixWake{0%{opacity:0;transform:translateX(7px)}100%{opacity:1;transform:translateX(0)}}

@media(max-width:900px){
 .shell{padding-left:13px;padding-right:13px}.local{display:none}.picker{flex-wrap:wrap}.save-picker{width:100%;flex-basis:100%;margin-bottom:8px}
 .picker .save-picker+*{margin-left:0}.picker .btn+.btn{margin-left:8px}.stats{flex-wrap:wrap}.stat{flex-basis:30%}
 .mini{width:33.333%}.raid-meter-wrap{display:none}.repair-bar{align-items:flex-end}.repair-bar p{padding-right:15px}.repair-actions{flex-direction:column}.repair-actions .btn+.btn{margin:8px 0 0}
 .drop-wrap{width:100%}.drop-zone-head{align-items:flex-end}.drop-zone-summary{flex-wrap:wrap;justify-content:flex-end}.drop-count{margin-bottom:5px}
 .drop-scan-panel{padding-right:20px}.drop-scan-panel .btn{position:relative;right:auto;top:auto;margin-top:13px}.item-summary-stats{flex-wrap:wrap}.item-summary-stat{flex-basis:42%;margin-bottom:6px}
 .help-grid{display:block}.help-item{width:100%}.help-quick{flex-wrap:wrap}.help-step{flex-basis:44%}
}
@media(prefers-reduced-motion:reduce){*{animation:none!important;transition:none!important}}
</style>
</head>
<body onload=""boot()"">
<div class=""window-bar"">
  <div class=""window-grip"" onmousedown=""beginWindowDrag()"">
    <div class=""window-emblem secret-trigger"" id=""secretModsTrigger"" aria-label=""Open ScrapLab workshop"" onselectstart=""return false"" onmousedown=""return secretTriggerMouseDown(event)"" onclick=""toggleSecretMods(event)""><div class=""window-emblem-mark"">
      <svg class=""logo-letter"" viewBox=""0 0 22 22"" aria-hidden=""true"">
        <circle class=""logo-world-core"" cx=""11"" cy=""11"" r=""7.2""></circle>
        <path class=""logo-world-line"" d=""M4.6 11h12.8M11 3.8v14.4M6.5 6.7c2.6 1.4 6.4 1.4 9 0M6.5 15.3c2.6-1.4 6.4-1.4 9 0M8.4 4.4c-2.2 3.7-2.2 9.5 0 13.2M13.6 4.4c2.2 3.7 2.2 9.5 0 13.2""></path>
        <path class=""logo-world-glint"" d=""M6.5 6.1c1.1-1.1 2.4-1.7 4-1.9""></path>
      </svg>
    </div></div>
    <div class=""window-title"">SCRAP LAB <span>SURVIVAL WORLD TOOLKIT</span></div>
  </div>
  <div class=""window-controls"">
    <button type=""button"" class=""window-button help"" id=""helpBtn"" title=""Help and tutorial"" aria-label=""Help and tutorial"" onclick=""openHelp()"">
      <svg class=""window-help-icon"" viewBox=""0 0 24 24"" aria-hidden=""true"" focusable=""false"">
        <circle class=""window-help-shadow"" cx=""12"" cy=""12"" r=""10""></circle>
        <circle class=""window-help-ring"" cx=""12"" cy=""12"" r=""9""></circle>
        <path class=""window-help-stem"" d=""M8.8 8.7C9 6.6 10.3 5.5 12.3 5.5C14.4 5.5 15.8 6.7 15.8 8.5C15.8 10 15 10.8 13.7 11.6C12.5 12.3 12 13.1 12 14.3""></path>
        <circle class=""window-help-dot"" cx=""12"" cy=""17.5"" r=""1.05""></circle>
      </svg>
    </button>
    <button type=""button"" class=""window-button minimize"" title=""Minimize"" aria-label=""Minimize"" onclick=""minimizeWindow()""></button>
    <button type=""button"" class=""window-button close"" title=""Close"" aria-label=""Close"" onclick=""closeWindow()""></button>
  </div>
</div>
<div class=""app-scroll"" id=""appScroll"">
<div class=""hazard"" id=""mainHazard""></div>
<div class=""shell"">
  <div class=""topbar"">
    <div class=""identity"" id=""identityPanel"">
      <div class=""brand-mark"">
        <svg class=""logo-letter"" viewBox=""0 0 22 22"" aria-hidden=""true"">
          <circle class=""logo-world-core"" cx=""11"" cy=""11"" r=""7.2""></circle>
          <path class=""logo-world-line"" d=""M4.6 11h12.8M11 3.8v14.4M6.5 6.7c2.6 1.4 6.4 1.4 9 0M6.5 15.3c2.6-1.4 6.4-1.4 9 0M8.4 4.4c-2.2 3.7-2.2 9.5 0 13.2M13.6 4.4c2.2 3.7 2.2 9.5 0 13.2""></path>
          <path class=""logo-world-glint"" d=""M6.5 6.1c1.1-1.1 2.4-1.7 4-1.9""></path>
        </svg>
      </div>
      <div><h1>SCRAP LAB</h1><p>INSPECT &middot; REPAIR &middot; TUNE</p></div>
    </div>
    <div class=""local""><b></b>OFFLINE / LOCAL SAVE ACCESS</div>
  </div>

  <div class=""panel selector-panel"" id=""selectorPanel"">
    <div class=""panel-title""><strong>WORLD SELECTOR</strong><span>SCRAP MECHANIC &middot; CHAPTER 2</span></div>
    <div class=""selector-body"">
      <div id=""gameBanner""></div>
      <div class=""picker"">
        <div class=""save-picker"" id=""savePicker"">
          <button type=""button"" class=""save-display"" id=""saveDisplay"" onclick=""toggleSaveMenu(event)"">
            <span class=""save-name"" id=""saveName"">SCANNING SURVIVAL SAVES...</span>
            <span class=""save-meta"" id=""saveMeta"">Checking the Scrap Mechanic user folder</span>
            <span class=""save-cog""></span>
          </button>
          <div class=""save-menu"" id=""saveMenu""></div>
        </div>
        <button class=""btn"" id=""browseBtn"" onclick=""browseSave()"">BROWSE</button>
        <button class=""btn btn-primary"" id=""analyzeBtn"" onclick=""analyzeSelected()"">ANALYZE WORLD</button>
      </div>
      <div class=""path-row""><span class=""path-label"">SAVE PATH</span><span class=""path"" id=""pathText"">Searching the Scrap Mechanic user directory...</span></div>
    </div>
  </div>

  <div class=""panel diagnostics"" id=""diagnosticsPanel"">
    <div class=""panel-title""><strong>WORLD DIAGNOSTICS</strong><span>PERFORMANCE &middot; CREATIONS &middot; RAID RECOVERY &middot; LOOSE ITEMS</span></div>
    <div class=""diagnostic-body"" id=""result"">
      <div class=""empty""><div class=""diamond""><span>?</span></div><h4>NO WORLD ANALYZED</h4><p>Select a Survival world and run the world diagnostic.</p></div>
      <div class=""world-map-station"" id=""worldMapStation""><div class=""world-map-card""><div class=""world-map-mark""><span>M</span></div><div class=""world-map-copy""><b>SURVIVAL CARTOGRAPHY LAB</b><strong>INTERACTIVE WORLD MAP</strong><p>Explore terrain, builds and tunnels in this save. Open the map and press W to switch worlds.</p><div class=""world-map-tags""><span>SAVED WORLDS</span><span>NO GAME EXPORT</span><span>WEBVIEW2 + BROWSER</span></div></div><div class=""world-map-action""><button type=""button"" class=""btn btn-primary"" onclick=""openWorldMap()"">OPEN WORLD MAP</button><small>GAME MUST BE CLOSED · READ-ONLY</small></div></div></div>
    </div>
  </div>
  <div class=""footer"">ONLY USER-CONFIRMED CREATIONS ARE EDITED &middot; VERIFIED BACKUP FIRST</div>
</div>
</div>
<div class=""scroll-track"" id=""scrollTrack""><div class=""scroll-thumb"" id=""scrollThumb""></div></div>

<div class=""creation-layer"" id=""creationLayer"">
  <main class=""creation-panel"" aria-labelledby=""creationPageTitle"">
    <div class=""creation-page-hazard""></div>
    <div class=""creation-page-head""><div class=""creation-page-mark""><span>C</span></div><div class=""creation-page-title""><strong id=""creationPageTitle"">WORLD CREATION CLEANER</strong><span>OFFLINE CONSTRUCTION AUDIT &middot; BACKUP-FIRST REMOVAL</span></div><div class=""creation-page-meta""><b id=""creationPageSave"">NO SAVE</b><span id=""creationPageStatus"">SCAN REQUIRED</span></div><button type=""button"" class=""creation-return"" onclick=""closeCreationCleaner()"">WORLD LAB</button></div>
    <div class=""creation-page-body"">
      <div class=""creation-toolbar""><input type=""text"" class=""creation-field"" id=""creationSearch"" placeholder=""SEARCH CREATIONS, SALVAGE, ENVIRONMENT, OR UUIDS..."" onkeyup=""queueCreationFilter()""/><select class=""creation-field"" id=""creationWorld"" onchange=""creationFiltersChanged()""><option value=""0"">ALL WORLDS</option></select><select class=""creation-field"" id=""creationFamily"" onchange=""creationFiltersChanged()""><option value=""ALL"">ALL OBJECT FAMILIES</option><option value=""CREATIONS"">PLAYER CREATIONS</option><option value=""SALVAGE &amp; DEBRIS"">SALVAGE &amp; DEBRIS</option><option value=""TREES"">TREES</option><option value=""ROCKS &amp; MINERALS"">ROCKS &amp; MINERALS</option><option value=""FARMABLES"">FARMABLES</option><option value=""PROPS &amp; DEBRIS"">PROPS &amp; DEBRIS</option><option value=""LOOT CONTAINERS"">LOOT CONTAINERS</option><option value=""PLANTED OBJECTS"">PLANTED OBJECTS</option><option value=""ENVIRONMENT"">OTHER ENVIRONMENT</option><option value=""PROTECTED SYSTEMS"">PROTECTED SYSTEMS</option></select><select class=""creation-field"" id=""creationClass"" onchange=""creationFiltersChanged()""><option value=""ALL"">ALL TYPES</option><option>LOOSE PHYSICAL PART</option><option>LOOSE SALVAGE &amp; DEBRIS</option><option>LIKELY PLAYER CREATION</option><option>ANCHORED CONSTRUCTION</option><option>ENVIRONMENT OBJECT</option><option>UNCERTAIN</option><option>PROTECTED WORLD STRUCTURE</option></select><select class=""creation-field"" id=""creationSort"" onchange=""creationFiltersChanged()""><option value=""relevance"">CLEANUP RELEVANCE</option><option value=""blocks-asc"">BLOCKS: LOW TO HIGH</option><option value=""blocks-desc"">BLOCKS: HIGH TO LOW</option><option value=""parts-asc"">PARTS: LOW TO HIGH</option><option value=""parts-desc"">PARTS: HIGH TO LOW</option><option value=""name"">NAME</option><option value=""world"">WORLD + POSITION</option></select><button type=""button"" class=""creation-filter-toggle"" id=""creationFilterToggle"" onclick=""toggleCreationFilters()"">FILTERS</button></div>
      <div class=""creation-advanced"" id=""creationAdvanced""><label class=""creation-mini-label"">BLOCKS MIN<input id=""creationMinBlocks"" type=""text"" onkeyup=""queueCreationFilter()""/></label><label class=""creation-mini-label"">BLOCKS &lt;<input id=""creationBelowBlocks"" type=""text"" onkeyup=""queueCreationFilter()""/></label><label class=""creation-mini-label"">PARTS MIN<input id=""creationMinParts"" type=""text"" onkeyup=""queueCreationFilter()""/></label><label class=""creation-mini-label"">PARTS &lt;<input id=""creationBelowParts"" type=""text"" onkeyup=""queueCreationFilter()""/></label><label class=""creation-mini-label"">BODIES MAX<input id=""creationMaxBodies"" type=""text"" onkeyup=""queueCreationFilter()""/></label><label class=""creation-mini-label"">JOINTS MAX<input id=""creationMaxJoints"" type=""text"" onkeyup=""queueCreationFilter()""/></label><select class=""creation-field"" id=""creationPhysical"" onchange=""creationFiltersChanged()""><option value=""ALL"">ANY PHYSICS</option><option value=""DYNAMIC"">DYNAMIC</option><option value=""ANCHORED"">ANCHORED</option></select><select class=""creation-field"" id=""creationStorage"" onchange=""creationFiltersChanged()""><option value=""-1"">ANY STORAGE</option><option value=""1"">HAS STORAGE</option><option value=""0"">NO STORAGE</option></select><label class=""creation-check""><input type=""checkbox"" id=""creationUnknown"" onchange=""creationFiltersChanged()""/>UNKNOWN UUID</label><label class=""creation-check""><input type=""checkbox"" id=""creationProtected"" onchange=""creationFiltersChanged()""/>SHOW PROTECTED SYSTEMS</label></div>
      <div class=""creation-work"" id=""creationWork""><section class=""creation-list-panel""><div class=""creation-list-head""><span id=""creationListCount"">0 RESULTS</span><span>ENVIRONMENT AND PROGRESSION SYSTEMS ARE VIEW-ONLY</span></div><div class=""creation-result-scroll"" id=""creationResultScroll"" onscroll=""creationListScrolled()""><div class=""creation-virtual-space"" id=""creationVirtualSpace""><div class=""creation-rows-window"" id=""creationRowsWindow""></div></div></div></section><aside class=""creation-inspector""><div class=""creation-inspector-head""><b id=""creationInspectorName"">SELECT AN OBJECT</b><span id=""creationInspectorState"">OVERVIEW, CONTENTS, AND SAFETY EVIDENCE</span></div><div class=""creation-tabs""><button type=""button"" class=""creation-tab active"" id=""creationTabOverview"" onclick=""setCreationInspectorTab('overview')"">OVERVIEW</button><button type=""button"" class=""creation-tab"" id=""creationTabItems"" onclick=""setCreationInspectorTab('items')"">CONTENTS</button><button type=""button"" class=""creation-tab"" id=""creationTabSafety"" onclick=""setCreationInspectorTab('safety')"">SAFETY</button></div><div class=""creation-inspector-scroll"" id=""creationInspectorScroll""><div class=""creation-empty-inspector"">SELECT A ROW TO INSPECT THIS WORLD OBJECT.</div></div></aside></div>
      <div class=""creation-selection-tray""><div class=""creation-selection-copy""><b id=""creationSelectionCount"">0 CREATIONS SELECTED</b><span>Uncertain results require one-at-a-time review. System structures cannot be selected.</span></div><button type=""button"" class=""btn"" id=""creationClearSelection"" onclick=""clearCreationSelection()"" disabled>CLEAR</button><button type=""button"" class=""btn creation-review-btn"" id=""creationReviewSelected"" onclick=""reviewCreationSelection(false)"" disabled>REVIEW SELECTED</button><button type=""button"" class=""btn btn-danger"" id=""creationBuildFilterSet"" onclick=""reviewCreationSelection(true)"">BUILD SET FROM FILTERS</button></div>
    </div>
  </main>
</div>

<div class=""hotfix-modal creation-cleanup-modal"" id=""creationCleanupModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""creationCleanupTitle"">
 <div class=""hotfix-dialog""><div class=""hotfix-hazard""></div><div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""creationCleanupTitle"">DELETE REVIEWED CREATIONS?</strong><span>DATABASE BACKUP &middot; DEPENDENCY-CLOSED TRANSACTION</span></div></div><div class=""hotfix-body""><div class=""creation-cleanup-stats"" id=""creationCleanupStats""></div><div class=""creation-review-list"" id=""creationReviewList""></div><div id=""creationCleanupWarnings""></div><label class=""creation-cleanup-ack"" id=""creationStorageAckWrap"" style=""display:none""><input type=""checkbox"" id=""creationStorageAck"" onchange=""updateCreationCleanupConfirm()""/>I UNDERSTAND THE STORED ITEMS WILL BE LOST</label><label class=""creation-cleanup-ack"" id=""creationUncertainAckWrap"" style=""display:none""><input type=""checkbox"" id=""creationUncertainAck"" onchange=""updateCreationCleanupConfirm()""/>I REVIEWED THIS UNCERTAIN CREATION AND ACCEPT THE RISK</label><div class=""hotfix-stop"">SCRAP MECHANIC MUST REMAIN CLOSED UNTIL DATABASE VERIFICATION FINISHES.</div></div><div class=""hotfix-foot""><div class=""hotfix-foot-note"">Recovery requires restoring the timestamped verified backup.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""closeCreationCleanupReview()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""creationCleanupConfirm"" onclick=""beginCreationCleanup()""><span>!</span>DELETE REVIEWED CREATIONS</button></div></div></div>
</div>

<div class=""secret-mods-layer"" id=""secretModsLayer"">
  <main class=""secret-mods-panel"" aria-labelledby=""secretModsTitle"">
    <div class=""secret-mods-hazard""></div>
    <div class=""secret-mods-head"">
      <div class=""secret-mods-mark"">
        <svg viewBox=""0 0 64 64"" aria-hidden=""true"" focusable=""false"">
          <polygon class=""secret-mods-mark-shadow"" points=""32,2 62,32 32,62 2,32""></polygon>
          <polygon class=""secret-mods-mark-rim"" points=""32,5 59,32 32,59 5,32""></polygon>
          <polygon class=""secret-mods-mark-face"" points=""32,9 55,32 32,55 9,32""></polygon>
          <path class=""secret-mods-letter-highlight"" transform=""translate(8 8.75) scale(.75)"" d=""M45 17H23L18 22V31L23 36H37L39 38V41L37 43H19V50H41L46 45V36L41 31H27L25 29V26L27 24H45Z""></path>
          <path class=""secret-mods-letter-face"" transform=""translate(8 8) scale(.75)"" d=""M45 17H23L18 22V31L23 36H37L39 38V41L37 43H19V50H41L46 45V36L41 31H27L25 29V26L27 24H45Z""></path>
        </svg>
      </div>
      <div class=""secret-mods-heading""><strong id=""secretModsTitle"">SUPER SECRET MODS</strong><span>EXPERIMENTAL PATCH BAY · AUTHORIZED MECHANICS ONLY</span></div>
      <div class=""secret-head-count"" id=""secretModHeadCount"">0 ACTIVE / 17 AVAILABLE</div>
      <button type=""button"" class=""secret-mods-close"" aria-label=""Return to World Lab"" onclick=""closeSecretMods()"">WORLD LAB</button>
    </div>
    <div class=""secret-mods-body"">
      <div class=""secret-mods-warning"">Optional game patches. Save repair stays separate; verified backups rotate automatically.</div>
      <div class=""secret-workspace"">
        <aside class=""secret-sidebar"">
          <div class=""secret-side-label"">PATCH CONTROL</div>
          <div class=""secret-mod-row secret-master-row"" id=""secretModsMasterRow"">
            <div class=""secret-mod-copy""><strong>MASTER SYSTEM</strong><span>Arm or safely remove the full patch catalog.</span></div>
            <button type=""button"" class=""secret-switch"" id=""secretModsMaster"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Super Secret Mods"" onclick=""toggleSecretModsEnabled()"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
          <div class=""secret-side-label"">CATEGORIES</div>
          <nav class=""secret-category-nav"" id=""secretCategoryNav"" aria-label=""Patch categories"">
            <button type=""button"" class=""secret-category active"" data-category=""all"" onclick=""setSecretCategory('all',this)"">ALL PATCHES</button>
            <button type=""button"" class=""secret-category"" data-category=""commands"" onclick=""setSecretCategory('commands',this)"">COMMAND TOOLS</button>
            <button type=""button"" class=""secret-category"" data-category=""movement"" onclick=""setSecretCategory('movement',this)"">MOVEMENT</button>
            <button type=""button"" class=""secret-category"" data-category=""machinery"" onclick=""setSecretCategory('machinery',this)"">MACHINERY</button>
            <button type=""button"" class=""secret-category"" data-category=""logistics"" onclick=""setSecretCategory('logistics',this)"">LOGISTICS</button>
            <button type=""button"" class=""secret-category"" data-category=""mining"" onclick=""setSecretCategory('mining',this)"">MINING</button>
            <button type=""button"" class=""secret-category"" data-category=""farming"" onclick=""setSecretCategory('farming',this)"">FARMING</button>
            <button type=""button"" class=""secret-category"" data-category=""raids"" onclick=""setSecretCategory('raids',this)"">RAID LOGIC</button>
            <button type=""button"" class=""secret-category"" data-category=""survival"" onclick=""setSecretCategory('survival',this)"">SURVIVAL</button>
          </nav>
          <div class=""secret-side-spacer""></div>
          <div class=""secret-side-note""><div><b>PATCH SAFETY ACTIVE</b><span>VERIFIED BACKUPS &middot; GUARDED REMOVAL</span></div></div>
          <div class=""secret-mods-status"" id=""secretModsStatus""><i></i><span>SECRET PATCH SYSTEM OFFLINE</span></div>
        </aside>
        <section class=""secret-catalog"">
      <div class=""secret-mods-catalog-head"">
        <div class=""secret-mods-catalog-label""><b>PATCH CATALOG</b><span id=""secretModCount"">0 ACTIVE &middot; 17 AVAILABLE</span></div>
        <div class=""secret-catalog-tools"">
          <button type=""button"" class=""secret-all-switch"" id=""allGameplayModsSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Enable all compatible gameplay mods"" onclick=""toggleAllGameplayMods()""><span class=""secret-all-label"">ALL MODS</span><span class=""secret-all-track""><i></i></span><b class=""secret-all-skipped"" id=""allGameplayModsSkipped""></b></button>
          <div class=""secret-mod-search""><input type=""text"" id=""secretModSearch"" aria-label=""Filter secret mods"" placeholder=""SEARCH PATCH CATALOG..."" onkeyup=""filterSecretMods()"" /></div>
        </div>
      </div>
      <div class=""secret-mods-list"" id=""secretModsList"">
        <div class=""secret-mod-row secret-mod-card locked"" id=""developerCommandsRow"" data-category=""commands"" data-search=""developer dev commands cheats unlimited god noclip fly flight spawntree tree collision spawn time raid host chat utility"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">COMMAND TOOLS &middot; WORLD-ALTERING</span><strong>DEVELOPER COMMANDS</strong><span>Unlock Survival developer tools plus /fly and guarded native-tree placement, with configurable player access.</span><em id=""developerCommandsState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""developerCommandsReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""developerCommandsUpdate"" aria-label=""Update Developer Commands"" onclick=""updateDeveloperCommandsMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-mod-options"" id=""developerCommandsOptions"" aria-label=""Open Developer Commands options"" onclick=""openDeveloperCommandOptions()"" disabled=""disabled"">OPTIONS</button>
            <button type=""button"" class=""secret-switch"" id=""developerCommandsSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Developer Commands"" onclick=""toggleDeveloperCommandsMod()"" disabled=""disabled"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""stackSizeModifierRow"" data-category=""survival"" data-search=""stack size modifier inventory capacity blocks interactives parts consumables multiplier options survival storage data shapesets modded items"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">INVENTORY &middot; CAPACITY</span><strong>STACK SIZE MODIFIER</strong><span>Scale every registered block, wedge, interactive, part, consumable, and ScrapLab item.</span><em id=""stackSizeModifierState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""stackSizeModifierReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""stackSizeModifierUpdate"" aria-label=""Apply Stack Size Modifier configuration update"" onclick=""updateStackSizeModifierMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-mod-options"" id=""stackSizeModifierOptions"" aria-label=""Open Stack Size Modifier options"" onclick=""openStackSizeModifierOptions()"">OPTIONS</button>
            <button type=""button"" class=""secret-switch"" id=""stackSizeModifierSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Stack Size Modifier"" onclick=""toggleStackSizeModifierMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""resourceLocatorRow"" data-category=""mining"" data-search=""resource locator dots haybot spine wood stone metal connect tool utility"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">UTILITY &middot; CONNECT TOOL</span><strong>RESOURCE LOCATOR DOTS</strong><span id=""resourceLocatorDescription"">Reveal haybot spines and refineable resource cores with an inactive Connect Tool output.</span><em id=""resourceLocatorState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""resourceLocatorReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""resourceLocatorUpdate"" aria-label=""Update Resource Locator Dots"" onclick=""updateResourceLocatorMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""resourceLocatorSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Resource Locator Dots"" onclick=""toggleResourceLocatorMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""fullSpeedCarryingRow"" data-category=""movement"" data-search=""full speed carrying carry sprint walking lift creation warehouse crate resource movement quality of life"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">MOVEMENT &middot; QUALITY OF LIFE</span><strong>FULL-SPEED CARRYING</strong><span>Walk normally and sprint while hand-carrying objects or moving creations with the Lift.</span><em id=""fullSpeedCarryingState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""fullSpeedCarryingReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""fullSpeedCarryingUpdate"" aria-label=""Update Full-Speed Carrying"" onclick=""updateFullSpeedCarryingMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""fullSpeedCarryingSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Full-Speed Carrying"" onclick=""toggleFullSpeedCarryingMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""betterEnginesRow"" data-category=""machinery"" data-search=""better engines electric gas power torque battery fuel efficiency vehicle machinery"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">MACHINERY &middot; POWERTRAIN</span><strong>BETTER ENGINES</strong><span>Give Electric Engines 10,000 gear power and make level-5 Electric and Gas Engines more efficient.</span><em id=""betterEnginesState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""betterEnginesReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""betterEnginesUpdate"" aria-label=""Update Better Engines"" onclick=""updateBetterEnginesMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""betterEnginesSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Better Engines"" onclick=""toggleBetterEnginesMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""betterFreezerBeehiveRow"" data-category=""farming machinery"" data-search=""better freezer beehive water container ice beeswax pigment flower production storage farming machinery automation"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">FARMING &middot; MACHINERY &middot; AUTOMATION</span><strong>BETTER FREEZER &amp; BEEHIVE</strong><span>Connect Freezers to Water Containers, produce 4x faster, and give newly placed machines five input slots.</span><em id=""betterFreezerBeehiveState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""betterFreezerBeehiveReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""betterFreezerBeehiveUpdate"" aria-label=""Update Better Freezer and Beehive"" onclick=""updateBetterFreezerBeehiveMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""betterFreezerBeehiveSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Better Freezer and Beehive"" onclick=""toggleBetterFreezerBeehiveMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""betterPlasmaDrillsRow"" data-category=""mining"" data-search=""better plasma drills mining power tool level 4 level 5 range radius battery speed save dangerous"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">MINING &middot; COMBAT &middot; SAVE-SENSITIVE</span><strong>BETTER PLASMA DRILLS</strong><span>Add level-4/5 upgrades, larger beams, and level-based unit damage up to 300 per second.</span><em id=""betterPlasmaDrillsState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""betterPlasmaDrillsReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""betterPlasmaDrillsUpdate"" aria-label=""Update Better Plasma Drills"" onclick=""updateBetterPlasmaDrillsMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-switch"" id=""betterPlasmaDrillsSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Better Plasma Drills"" onclick=""toggleBetterPlasmaDrillsMod()"" disabled=""disabled"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""raidDetectorRow"" data-category=""raids automation"" data-search=""raid detector sensor beacon logic scheduled active 256 meter trader caged farmer automation save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">RAIDS &middot; LOGIC AUTOMATION &middot; SAVE-SENSITIVE</span><strong>RAID DETECTOR</strong><span>Power engines, controllers, and logic while a scheduled or active raid is within 256 meters.</span><em id=""raidDetectorState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""raidDetectorReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""raidDetectorUpdate"" aria-label=""Update Raid Detector"" onclick=""updateRaidDetectorMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-switch"" id=""raidDetectorSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Raid Detector"" onclick=""toggleRaidDetectorMod()"" disabled=""disabled"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""treeSaplingsRow"" data-category=""farming survival"" data-search=""tree saplings reforestation small medium pine spruce large plant grow fertilizer hideout trader tomato crates farming save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">FARMING &middot; REFORESTATION &middot; SAVE-SENSITIVE</span><strong>TREE SAPLINGS</strong><span>Grow four tree species. Recover saplings from native crowns or trade packed tomato crates at the Hideout.</span><em id=""treeSaplingsState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""treeSaplingsReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""treeSaplingsUpdate"" aria-label=""Update Tree Saplings"" onclick=""updateTreeSaplingsMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""treeSaplingsSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Tree Saplings"" onclick=""toggleTreeSaplingsMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""aerodynamicWingsRow"" data-category=""machinery movement"" data-search=""aerodynamic wings flight aircraft plane lift rudder tail fin airfoil drag glide bearing angled fixed pitch 15 30 45 propeller craftbot save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">FLIGHT &middot; MACHINERY &middot; SAVE-SENSITIVE</span><strong>AERODYNAMIC WINGS</strong><span>Craft 15 wings including 15&deg;, 30&deg; and 45&deg; angled panels. Pause flight to keep your parts.</span><em id=""aerodynamicWingsState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""aerodynamicWingsReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""aerodynamicWingsUpdate"" aria-label=""Update Aerodynamic Wings"" onclick=""updateAerodynamicWingsMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-mod-options"" id=""wingFlightMode"" aria-label=""Pause wing flight"" onclick=""toggleWingFlight()"" style=""display:none"">PAUSE</button><button type=""button"" class=""secret-switch"" id=""aerodynamicWingsSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Aerodynamic Wings"" onclick=""toggleAerodynamicWingsMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""portableProductionRow"" data-category=""machinery logistics survival"" data-search=""portable production mini resource collector sticks rods mini refiner refinebot refining robot metal wood vacuum pipes chest wireless vehicle craftbot save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">MACHINERY &middot; LOGISTICS &middot; SAVE-SENSITIVE</span><strong>PORTABLE PRODUCTION</strong><span>Craft a nine-stick Mini Resource Collector and a five-slot Mini Refinebot with a rear outlet for chests and vacuum pipes.</span><em id=""portableProductionState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""portableProductionReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""portableProductionUpdate"" aria-label=""Update Portable Production"" onclick=""updatePortableProductionMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""portableProductionSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Portable Production"" onclick=""togglePortableProductionMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""betterCraftingRow"" data-category=""machinery survival"" data-search=""better crafting craftbot costs decoration decorative pipes trims material metal recipe quantities yield batch recycle salvage scrap metal block totebot tote bot heads bass percussion synth voice blip"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">CRAFTBOT &middot; DECORATION &middot; RECYCLING</span><strong>BETTER CRAFTING</strong><span>Improve 61 decoration recipes. Recycle any one Totebot Head into five Scrap Metal Blocks.</span><em id=""betterCraftingState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""betterCraftingReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""betterCraftingUpdate"" aria-label=""Update Better Crafting"" onclick=""updateBetterCraftingMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""betterCraftingSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Better Crafting"" onclick=""toggleBetterCraftingMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""wirelessVacuumPipeRow"" data-category=""logistics automation machinery"" data-search=""wireless vacuum pipe logistics automation link auto send receive pump water overflow cross world overworld underground paint color channel craftbot save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">LOGISTICS &middot; PIPE AUTOMATION &middot; SAVE-SENSITIVE</span><strong>WIRELESS VACUUM PIPE</strong><span>Link same-color networks or route Send to Receive across worlds. Turn off Auto Send on a Link to keep machine output local.</span><em id=""wirelessVacuumPipeState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""wirelessVacuumPipeReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""wirelessVacuumPipeUpdate"" aria-label=""Update Wireless Vacuum Pipe"" onclick=""updateWirelessVacuumPipeMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-switch"" id=""wirelessVacuumPipeSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Wireless Vacuum Pipe"" onclick=""toggleWirelessVacuumPipeMod()"" disabled=""disabled"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""networkStorageChestRow"" data-category=""logistics automation"" data-search=""network storage chest inventory catalog sorting deposit wireless cross world logistics craftbot save sensitive"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">LOGISTICS &middot; INVENTORY &middot; SAVE-SENSITIVE</span><strong>NETWORK STORAGE CHEST</strong><span>Browse local or wireless storage, smart-route deposits, and move selected stacks explicitly to either side.</span><em id=""networkStorageChestState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""networkStorageChestReason""></span></div>
          <div class=""secret-mod-actions"">
            <button type=""button"" class=""secret-mod-options"" id=""networkStorageChestUpdate"" aria-label=""Update Network Storage Chest"" onclick=""updateNetworkStorageChestMod()"" style=""display:none"">UPDATE</button>
            <button type=""button"" class=""secret-switch"" id=""networkStorageChestSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Network Storage Chest"" onclick=""toggleNetworkStorageChestMod()"" disabled=""disabled"">
              <span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span>
            </button>
          </div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""revivalBuffRow"" data-category=""survival"" data-search=""revival baguette buffs pizza veggie burger perk knockout death revive multiplayer survival"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">SURVIVAL &middot; REVIVAL</span><strong>REVIVAL BUFF RECOVERY</strong><span>Revival Baguettes restore every pizza and veggie-burger buff held when the player was knocked out.</span><em id=""revivalBuffState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""revivalBuffReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""revivalBuffUpdate"" aria-label=""Update Revival Buff Recovery"" onclick=""updateRevivalBuffMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""revivalBuffSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Revival Buff Recovery"" onclick=""toggleRevivalBuffMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""chemicalFertilizerRow"" data-category=""farming"" data-search=""chemical fertilizer splash farm plot grow bed red farmbot projectile farming dependency"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">FARMING &middot; PROJECTILES</span><strong>CHEMICAL FERTILIZER SPLASH</strong><span>Chemical shots fertilize plots; Red Farmbot pesticide fertilizes a 2.5-block radius.</span><em id=""chemicalFertilizerState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""chemicalFertilizerReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""chemicalFertilizerUpdate"" aria-label=""Update Chemical Fertilizer Splash"" onclick=""updateChemicalFertilizerMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""chemicalFertilizerSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Chemical Fertilizer Splash"" onclick=""toggleChemicalFertilizerMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mod-row secret-mod-card locked"" id=""dualFluidCannonRow"" data-category=""machinery farming"" data-search=""dual fluid water cannon chemical container logic projectile farming dependency dangerous save"">
          <div class=""secret-mod-copy""><span class=""secret-mod-tag"">MACHINERY &middot; SAVE-SENSITIVE</span><strong>DUAL-FLUID WATER CANNON</strong><span>Connect Water and Chemical Containers; each logic pulse fires every available liquid.</span><em id=""dualFluidCannonState"">NOT INSTALLED</em><span class=""secret-compat-reason"" id=""dualFluidCannonReason""></span></div>
          <div class=""secret-mod-actions""><button type=""button"" class=""secret-mod-options"" id=""dualFluidCannonUpdate"" aria-label=""Update Dual-Fluid Water Cannon"" onclick=""updateDualFluidCannonMod()"" style=""display:none"">UPDATE</button><button type=""button"" class=""secret-switch"" id=""dualFluidCannonSwitch"" role=""switch"" aria-checked=""false"" aria-label=""Toggle Dual-Fluid Water Cannon"" onclick=""toggleDualFluidCannonMod()"" disabled=""disabled""><span class=""secret-switch-track""></span><span class=""secret-switch-knob""></span></button></div>
        </div>
        <div class=""secret-mods-empty"" id=""secretModsEmpty"">NO PATCHES MATCH THIS FILTER</div>
      </div>
      <div class=""secret-mods-feedback"" id=""secretModsFeedback""></div>
      <div class=""secret-mods-slots""><b>DEPENDENCY-SAFE CATALOG</b>Linked patches install and roll back together; risky removals require confirmation.</div>
        </section>
      </div>
    </div>
  </main>
</div>

<div class=""hotfix-modal item-clear-modal"" id=""itemClearModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""itemClearTitle"" onclick=""itemClearBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""hotfix-alert""><span>!</span></div>
      <div class=""hotfix-title""><strong id=""itemClearTitle"">REMOVE LOOSE WORLD ITEM?</strong><span id=""itemClearKicker"">BACKUP-FIRST WORLD CLEANUP</span></div>
    </div>
    <div class=""hotfix-body"">
      <div class=""item-confirm-preview"" id=""itemClearPreview""></div>
      <p class=""hotfix-intro"" id=""itemClearIntro"">ScrapLab will remove only the selected loose pickup and its matching Lua storage record.</p>
      <ul class=""hotfix-checks"">
        <li>A timestamped database backup is created and integrity-checked first.</li>
        <li>Player inventories, builds, containers, quests, terrain, and raid storage are left alone.</li>
        <li>The removed item can be recovered only by restoring the backup.</li>
      </ul>
      <div class=""hotfix-stop"">SCRAP MECHANIC MUST REMAIN CLOSED UNTIL VERIFICATION FINISHES.</div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"">Cancel if this is not the correct world or pickup.</div>
      <div class=""hotfix-buttons"">
        <button type=""button"" class=""btn"" onclick=""closeItemClearConfirm()"">CANCEL</button>
        <button type=""button"" class=""btn hotfix-confirm"" id=""itemClearConfirmButton"" onclick=""confirmDroppedItemClear()""><span>!</span>REMOVE THIS DROP</button>
      </div>
    </div>
  </div>
</div>

<div class=""hotfix-modal item-summary-modal"" id=""itemSummaryModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""itemSummaryTitle"" onclick=""itemSummaryBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""item-summary-emblem""><svg viewBox=""0 0 64 64"" width=""58"" height=""58"" aria-hidden=""true""><polygon points=""32,3 61,32 32,61 3,32""></polygon><text x=""32"" y=""39"">&Sigma;</text></svg></div>
      <div class=""hotfix-title""><strong id=""itemSummaryTitle"">LOOSE ITEM TOTALS</strong><span>VALUE-SORTED WORLD INVENTORY REPORT</span></div>
    </div>
    <div class=""hotfix-body"">
      <div class=""item-summary-stats"" id=""itemSummaryStats""></div>
      <div class=""item-summary-scroll-shell""><div class=""item-summary-list"" id=""itemSummaryList""></div><div class=""item-summary-scroll-track"" id=""itemSummaryScrollTrack"" onmousedown=""itemSummaryTrackDown(event)""><div class=""item-summary-scroll-thumb"" id=""itemSummaryScrollThumb"" onmousedown=""itemSummaryThumbDown(event)""></div></div></div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"">Counts include only decoded loose pickups, not containers, player inventories, or placed creations.</div>
      <div class=""hotfix-buttons""><button type=""button"" class=""btn btn-primary"" onclick=""closeItemSummary()"">CLOSE REPORT</button></div>
    </div>
  </div>
</div>

<div class=""hotfix-modal cannon-danger-modal"" id=""wirelessVacuumPipeDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""wirelessVacuumPipeDangerTitle"" onclick=""wirelessVacuumPipeDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""wirelessVacuumPipeDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>WIRELESS VACUUM PIPE REMOVAL</span></div></div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Removing this mod unregisters the permanent Wireless Vacuum Pipe UUID. A save that still contains the part may lose it or fail to load correctly.</p>
      <ul class=""hotfix-checks""><li>Cancel and launch Scrap Mechanic while Wireless Vacuum Pipe is still installed.</li><li>Remove every pipe from placed worlds, including every underground world.</li><li>Clear every player inventory, hotbar, container, Lift, and saved creation that contains the part.</li><li>Save every affected world, exit completely, and wait for ScrapLab to unlock.</li></ul>
      <div class=""hotfix-stop"">DO NOT CONTINUE WHILE A WIRELESS VACUUM PIPE STILL EXISTS IN ANY SAVE OR CREATION.</div>
      <div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""wirelessVacuumPipeDangerAck"" onchange=""updateWirelessVacuumPipeDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I removed every Wireless Vacuum Pipe and saved all affected worlds.</span></label></div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel is the safe choice if you are not completely sure.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""wirelessVacuumPipeDangerCancel"" onclick=""closeWirelessVacuumPipeDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""wirelessVacuumPipeDangerConfirmButton"" onclick=""confirmWirelessVacuumPipeDangerChange()"" disabled=""disabled""><span>!</span>I REMOVED EVERY WIRELESS VACUUM PIPE - DISABLE</button></div></div>
  </div>
</div>

<div class=""hotfix-modal cannon-danger-modal"" id=""raidDetectorDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""raidDetectorDangerTitle"" onclick=""raidDetectorDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""raidDetectorDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>RAID DETECTOR REMOVAL</span></div></div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Removing this mod unregisters the permanent Raid Detector UUID. A world that still contains the part may lose it or fail to load correctly.</p>
      <ul class=""hotfix-checks""><li>Cancel and launch Scrap Mechanic while Raid Detector is still installed.</li><li>Remove every detector from worlds, inventories, containers, and lifts.</li><li>Save every affected world, exit completely, and wait for ScrapLab to unlock.</li></ul>
      <div class=""hotfix-stop"">DO NOT CONTINUE WHILE A RAID DETECTOR STILL EXISTS IN ANY SAVE.</div>
      <div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""raidDetectorDangerAck"" onchange=""updateRaidDetectorDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I removed every Raid Detector and saved all affected worlds.</span></label></div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel is the safe choice if you are not completely sure.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""raidDetectorDangerCancel"" onclick=""closeRaidDetectorDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""raidDetectorDangerConfirmButton"" onclick=""confirmRaidDetectorDangerChange()"" disabled=""disabled""><span>!</span>I REMOVED EVERY RAID DETECTOR - DISABLE</button></div></div>
  </div>
</div>

<div class=""hotfix-modal cannon-danger-modal"" id=""treeSaplingsDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""treeSaplingsDangerTitle"" onclick=""treeSaplingsDangerBackdropClick(event)"">
  <div class=""hotfix-dialog""><div class=""hotfix-stripe""></div><div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""treeSaplingsDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>TREE SAPLINGS REMOVAL</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"">Removing this mod unregisters all four sapling items and planted saplings. Fully grown native trees remain safe.</p><ul class=""hotfix-checks""><li>Remove every Small, Medium, Pine, and Large Sapling from inventories, hotbars, chests, lifts, dropped loot, and saved creations.</li><li>Uproot every planted sapling.</li><li>Save every affected world and close Scrap Mechanic completely.</li></ul><div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""treeSaplingsDangerAck"" onchange=""updateTreeSaplingsDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I removed every sapling item and planted sapling.</span></label></div></div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Fully grown native trees do not need removal.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""closeTreeSaplingsDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""treeSaplingsDangerConfirmButton"" onclick=""confirmTreeSaplingsDangerChange()"" disabled=""disabled""><span>!</span>I REMOVED EVERY SAPLING ITEM AND PLANTED SAPLING - DISABLE</button></div></div></div>
</div>
<div class=""hotfix-modal cannon-danger-modal"" id=""portableProductionDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""portableProductionDangerTitle"" onclick=""portableProductionDangerBackdropClick(event)"">
  <div class=""hotfix-dialog""><div class=""hotfix-stripe""></div><div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""portableProductionDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>PORTABLE PRODUCTION REMOVAL</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"">Removing these machines can break worlds that still contain them.</p><ul class=""hotfix-checks""><li>Back up each affected save. Empty both machines, then clear them from vehicles, lifts, storage, inventories and dropped items.</li><li>Finish or cancel both recipes and empty the Craftbot output.</li><li>Save your worlds and close Scrap Mechanic completely.</li></ul><div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""portableProductionDangerAck"" onchange=""updatePortableProductionDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I backed up my saves and removed both machines.</span></label></div></div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Both machines will be removed.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""closePortableProductionDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""portableProductionDangerConfirmButton"" onclick=""confirmPortableProductionDangerChange()"" disabled=""disabled""><span>!</span>REMOVE BOTH MACHINES</button></div></div></div>
</div>
<div class=""hotfix-modal cannon-danger-modal"" id=""aerodynamicWingsDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""aerodynamicWingsDangerTitle"" onclick=""aerodynamicWingsDangerBackdropClick(event)"">
  <div class=""hotfix-dialog""><div class=""hotfix-stripe""></div><div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""aerodynamicWingsDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>AERODYNAMIC WINGS REMOVAL</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"">Removing all 15 wing types can break worlds that still contain them. To keep your aircraft, cancel and choose PAUSE.</p><ul class=""hotfix-checks""><li>Back up every affected save. Clear wings from creations, lifts, inventories, storage and dropped items.</li><li>Finish or cancel every queued wing recipe and empty the Craftbot output.</li><li>Save your worlds and close Scrap Mechanic completely.</li></ul><div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""aerodynamicWingsDangerAck"" onchange=""updateAerodynamicWingsDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I backed up my saves and removed every wing.</span></label></div></div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">PAUSE keeps all wings registered.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""closeAerodynamicWingsDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""aerodynamicWingsDangerConfirmButton"" onclick=""confirmAerodynamicWingsDangerChange()"" disabled=""disabled""><span>!</span>REMOVE ALL WING TYPES</button></div></div></div>
</div>
<div class=""hotfix-modal cannon-danger-modal"" id=""networkStorageChestDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""networkStorageChestDangerTitle"" onclick=""networkStorageChestDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""networkStorageChestDangerTitle"">SAVE PART COMPATIBILITY DANGER</strong><span>NETWORK STORAGE CHEST REMOVAL</span></div></div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Removing this mod unregisters the permanent Network Storage Chest UUID. A save containing the part may lose it or fail to load correctly.</p>
      <ul class=""hotfix-checks""><li>Empty every Network Storage Chest deposit tray first.</li><li>Remove every terminal from worlds, inventories, containers, Lifts, and saved creations.</li><li>Save every affected world, exit completely, and wait for ScrapLab to unlock.</li></ul>
      <div class=""hotfix-stop"">DO NOT CONTINUE WHILE A NETWORK STORAGE CHEST STILL EXISTS IN ANY SAVE OR CREATION.</div>
      <div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""networkStorageChestDangerAck"" onchange=""updateNetworkStorageChestDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I emptied and removed every Network Storage Chest and saved all affected worlds.</span></label></div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel is the safe choice if you are not completely sure.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""closeNetworkStorageChestDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""networkStorageChestDangerConfirmButton"" onclick=""confirmNetworkStorageChestDangerChange()"" disabled=""disabled""><span>!</span>I REMOVED EVERY NETWORK STORAGE CHEST - DISABLE</button></div></div>
  </div>
</div>

<div class=""hotfix-modal cannon-danger-modal"" id=""plasmaDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""plasmaDangerTitle"" onclick=""plasmaDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""plasmaDangerTitle"">SAVE COMPATIBILITY DANGER</strong><span>BETTER PLASMA DRILLS REMOVAL</span></div></div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Removing this mod unregisters the permanent level-4 and level-5 drill UUIDs. Worlds that still contain those parts may lose them or fail to load correctly.</p>
      <ul class=""hotfix-checks""><li>Cancel and launch Scrap Mechanic while Better Plasma Drills is still installed.</li><li>Downgrade or remove every level-4 and level-5 drill from worlds, inventories, containers, and lifts.</li><li>Save every affected world, exit completely, and wait for ScrapLab to unlock.</li></ul>
      <div class=""hotfix-stop"">DO NOT CONTINUE WHILE ANY ADVANCED PLASMA DRILL STILL EXISTS IN A SAVE.</div>
      <div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""plasmaDangerAck"" onchange=""updatePlasmaDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I removed every level-4 and level-5 drill and saved all affected worlds.</span></label></div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel is the safe choice if you are not completely sure.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""plasmaDangerCancel"" onclick=""closePlasmaDangerConfirm()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""plasmaDangerConfirmButton"" onclick=""confirmPlasmaDangerChange()"" disabled=""disabled""><span>!</span>I REMOVED THE ADVANCED DRILLS - DISABLE</button></div></div>
  </div>
</div>

<div class=""hotfix-modal cannon-danger-modal"" id=""cannonDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""cannonDangerTitle"" onclick=""cannonDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""hotfix-alert""><span>!</span></div>
      <div class=""hotfix-title""><strong id=""cannonDangerTitle"">CREATION / SAVE COMPATIBILITY DANGER</strong><span id=""cannonDangerKicker"">DUAL-FLUID WATER CANNON REMOVAL</span></div>
    </div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Worlds saved with a Chemical Container connected to a mounted water cannon can fail to load correctly after the original two-input cannon script is restored.</p>
      <ul class=""hotfix-checks"">
        <li>Cancel this warning and launch Scrap Mechanic while the mod is still installed.</li>
        <li>Disconnect every Chemical Container wire from every mounted water cannon.</li>
        <li>Save each affected world, exit to Windows, and wait for ScrapLab to unlock.</li>
      </ul>
      <div class=""hotfix-stop"">DO NOT CONTINUE UNTIL EVERY CHEMICAL CANNON CONNECTION IS REMOVED AND THE WORLD IS SAVED.</div>
      <div class=""cannon-danger-ack"">
        <label><input type=""checkbox"" id=""cannonDangerAck"" onchange=""updateCannonDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I disconnected every Chemical Container from mounted water cannons and saved all affected worlds.</span></label>
      </div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"">Cancel is the safe choice if you are not completely sure.</div>
      <div class=""hotfix-buttons"">
        <button type=""button"" class=""btn"" id=""cannonDangerCancel"" onclick=""closeCannonDangerConfirm()"">CANCEL</button>
        <button type=""button"" class=""btn hotfix-confirm"" id=""cannonDangerConfirmButton"" onclick=""confirmCannonDangerChange()"" disabled=""disabled""><span>!</span>DISABLE CANNON MOD</button>
      </div>
    </div>
  </div>
</div>

<div class=""hotfix-modal developer-command-modal"" id=""developerCommandModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""developerCommandTitle"" onclick=""developerCommandBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""hotfix-alert""><span>!</span></div>
      <div class=""hotfix-title""><strong id=""developerCommandTitle"">DEVELOPER COMMAND OPTIONS</strong><span>PLAYER ACCESS CONTROL &middot; BUILT-IN SURVIVAL TOOLS</span></div>
    </div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"" id=""developerCommandIntro"">Choose who can use commands when you host. Quests, starting items and normal Survival rules stay unchanged.</p>
      <div class=""command-access-grid"">
        <button type=""button"" class=""command-access-option selected"" id=""developerModeHost"" onclick=""selectDeveloperCommandMode('host')"">
          <span class=""command-access-bolt""></span><strong>HOST ONLY</strong><small>RECOMMENDED</small><span>Only the world host can use commands. Joined players receive normal Survival controls.</span>
        </button>
        <button type=""button"" class=""command-access-option"" id=""developerModeEveryone"" onclick=""selectDeveloperCommandMode('everyone')"">
          <span class=""command-access-bolt""></span><strong>EVERY PLAYER</strong><small>HIGH TRUST REQUIRED</small><span>Guests with the updated patch can use world-changing commands while connected.</span>
        </button>
      </div>
      <ul class=""hotfix-checks"">
        <li>Includes /unlimited, /god, /fly, /spawntree, /growalltree, /spawn, time controls, item commands, and raid utilities.</li>
        <li>/fly follows your view direction, passes through collisions, and protects only the flying player from damage.</li>
        <li>/kick and /ban remain restricted to the host in both access modes.</li>
        <li>Use the updated command patch on each PC. Commands you run can permanently change the world.</li>
      </ul>
      <div class=""command-everyone-warning"" id=""developerEveryoneWarning"">
        <div class=""hotfix-stop"">ANY JOINED PLAYER COULD SPAWN UNITS, CHANGE RAIDS OR TIME, GRANT ITEMS, OR ALTER OTHER WORLD STATE.</div>
        <div class=""command-access-ack""><label><input type=""checkbox"" id=""developerEveryoneAck"" onchange=""updateDeveloperCommandOptionButton()"" /><span class=""command-access-box""></span><span>I trust every player who may join and understand their commands can permanently change the world.</span></label></div>
      </div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"" id=""developerCommandFootNote"">Close Scrap Mechanic before applying this access mode.</div>
      <div class=""hotfix-buttons"">
        <button type=""button"" class=""btn"" onclick=""closeDeveloperCommandConfirm()"">CANCEL</button>
        <button type=""button"" class=""btn hotfix-confirm"" id=""developerCommandConfirmButton"" onclick=""applyDeveloperCommandOptions()""><span>!</span>INSTALL HOST ONLY</button>
      </div>
    </div>
  </div>
</div>

<div class=""hotfix-modal stack-size-modal"" id=""stackSizeModifierModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""stackSizeModifierTitle"" onclick=""stackSizeModifierBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""stack-size-emblem"" aria-hidden=""true""><span></span><i></i><b></b></div>
      <div class=""hotfix-title""><strong id=""stackSizeModifierTitle"">STACK SIZE MODIFIER</strong><span>INVENTORY CAPACITY CONTROL &middot; LOCAL CONFIGURATION PROFILE</span></div>
    </div>
    <div class=""hotfix-body"">
      <div class=""stack-size-intro""><span>Set every category together, then tune individual item types without changing the others.</span><b>VALID RANGE &middot; 1X&ndash;20X</b></div>
      <section class=""stack-size-global"" aria-labelledby=""stackGlobalLabel"">
        <div class=""stack-size-global-copy""><strong id=""stackGlobalLabel"">GLOBAL BULK SETTER</strong><span>Changing this value writes the same draft multiplier to all four categories.</span></div>
        <div class=""stack-size-mix"" id=""stackSizeMixIndicator"">CUSTOM MIX</div>
        <div class=""stack-stepper"">
          <button type=""button"" class=""stack-step-button"" id=""stackGlobalMinus"" aria-label=""Decrease every stack multiplier"" onclick=""adjustStackSizeMultiplier('global',-1)"">&minus;</button>
          <label class=""stack-value-shell"" id=""stackGlobalShell""><input class=""stack-value-input"" id=""stackGlobalInput"" type=""text"" inputmode=""numeric"" maxlength=""2"" aria-label=""Global stack multiplier"" onfocus=""beginStackSizeInput('global')"" oninput=""filterStackSizeInput(this)"" onblur=""commitStackSizeInput('global')"" onkeydown=""stackSizeInputKey(event,'global')"" /><span class=""stack-value-unit"">&times;</span></label>
          <button type=""button"" class=""stack-step-button"" id=""stackGlobalPlus"" aria-label=""Increase every stack multiplier"" onclick=""adjustStackSizeMultiplier('global',1)"">+</button>
        </div>
      </section>
      <div class=""stack-size-grid"">
        <section class=""stack-size-module blocks"" aria-labelledby=""stackBlocksLabel"">
          <div class=""stack-size-module-head""><div><strong id=""stackBlocksLabel"">BLOCKS</strong><span>Building blocks and wedges.</span></div><i class=""stack-size-type-dot""></i></div>
          <div class=""stack-stepper""><button type=""button"" class=""stack-step-button"" id=""stackBlocksMinus"" aria-label=""Decrease Blocks multiplier"" onclick=""adjustStackSizeMultiplier('blocks',-1)"">&minus;</button><label class=""stack-value-shell"" id=""stackBlocksShell""><input class=""stack-value-input"" id=""stackBlocksInput"" type=""text"" inputmode=""numeric"" maxlength=""2"" aria-label=""Blocks stack multiplier"" onfocus=""beginStackSizeInput('blocks')"" oninput=""filterStackSizeInput(this)"" onblur=""commitStackSizeInput('blocks')"" onkeydown=""stackSizeInputKey(event,'blocks')"" /><span class=""stack-value-unit"">&times;</span></label><button type=""button"" class=""stack-step-button"" id=""stackBlocksPlus"" aria-label=""Increase Blocks multiplier"" onclick=""adjustStackSizeMultiplier('blocks',1)"">+</button></div>
        </section>
        <section class=""stack-size-module interactives"" aria-labelledby=""stackInteractivesLabel"">
          <div class=""stack-size-module-head""><div><strong id=""stackInteractivesLabel"">INTERACTIVES</strong><span>Machines, seats, containers, and controls.</span></div><i class=""stack-size-type-dot""></i></div>
          <div class=""stack-stepper""><button type=""button"" class=""stack-step-button"" id=""stackInteractivesMinus"" aria-label=""Decrease Interactives multiplier"" onclick=""adjustStackSizeMultiplier('interactives',-1)"">&minus;</button><label class=""stack-value-shell"" id=""stackInteractivesShell""><input class=""stack-value-input"" id=""stackInteractivesInput"" type=""text"" inputmode=""numeric"" maxlength=""2"" aria-label=""Interactives stack multiplier"" onfocus=""beginStackSizeInput('interactives')"" oninput=""filterStackSizeInput(this)"" onblur=""commitStackSizeInput('interactives')"" onkeydown=""stackSizeInputKey(event,'interactives')"" /><span class=""stack-value-unit"">&times;</span></label><button type=""button"" class=""stack-step-button"" id=""stackInteractivesPlus"" aria-label=""Increase Interactives multiplier"" onclick=""adjustStackSizeMultiplier('interactives',1)"">+</button></div>
        </section>
        <section class=""stack-size-module parts"" aria-labelledby=""stackPartsLabel"">
          <div class=""stack-size-module-head""><div><strong id=""stackPartsLabel"">PARTS</strong><span>Crafting parts and construction resources.</span></div><i class=""stack-size-type-dot""></i></div>
          <div class=""stack-stepper""><button type=""button"" class=""stack-step-button"" id=""stackPartsMinus"" aria-label=""Decrease Parts multiplier"" onclick=""adjustStackSizeMultiplier('parts',-1)"">&minus;</button><label class=""stack-value-shell"" id=""stackPartsShell""><input class=""stack-value-input"" id=""stackPartsInput"" type=""text"" inputmode=""numeric"" maxlength=""2"" aria-label=""Parts stack multiplier"" onfocus=""beginStackSizeInput('parts')"" oninput=""filterStackSizeInput(this)"" onblur=""commitStackSizeInput('parts')"" onkeydown=""stackSizeInputKey(event,'parts')"" /><span class=""stack-value-unit"">&times;</span></label><button type=""button"" class=""stack-step-button"" id=""stackPartsPlus"" aria-label=""Increase Parts multiplier"" onclick=""adjustStackSizeMultiplier('parts',1)"">+</button></div>
        </section>
        <section class=""stack-size-module consumables"" aria-labelledby=""stackConsumablesLabel"">
          <div class=""stack-size-module-head""><div><strong id=""stackConsumablesLabel"">CONSUMABLES</strong><span>Food, ammo, fuel, seeds, and supplies.</span></div><i class=""stack-size-type-dot""></i></div>
          <div class=""stack-stepper""><button type=""button"" class=""stack-step-button"" id=""stackConsumablesMinus"" aria-label=""Decrease Consumables multiplier"" onclick=""adjustStackSizeMultiplier('consumables',-1)"">&minus;</button><label class=""stack-value-shell"" id=""stackConsumablesShell""><input class=""stack-value-input"" id=""stackConsumablesInput"" type=""text"" inputmode=""numeric"" maxlength=""2"" aria-label=""Consumables stack multiplier"" onfocus=""beginStackSizeInput('consumables')"" oninput=""filterStackSizeInput(this)"" onblur=""commitStackSizeInput('consumables')"" onkeydown=""stackSizeInputKey(event,'consumables')"" /><span class=""stack-value-unit"">&times;</span></label><button type=""button"" class=""stack-step-button"" id=""stackConsumablesPlus"" aria-label=""Increase Consumables multiplier"" onclick=""adjustStackSizeMultiplier('consumables',1)"">+</button></div>
        </section>
      </div>
      <div class=""stack-config-notice"">CONFIGURATION ONLY &mdash; GAME FILES ARE NOT CHANGED YET.</div>
      <div class=""stack-size-status"" id=""stackSizeModifierStatus"">Save the profile here, then install or update it from the Patch Catalog.</div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"" id=""stackSizeModifierFootNote"">Values are stored locally in ScrapLab.</div>
      <div class=""hotfix-buttons""><button type=""button"" class=""btn"" onclick=""resetStackSizeModifierOptions()"">RESET TO 1X</button><button type=""button"" class=""btn"" onclick=""requestCloseStackSizeModifierOptions(false)"">CANCEL</button><button type=""button"" class=""btn stack-size-save"" id=""stackSizeModifierSave"" onclick=""saveStackSizeModifierOptions()"">SAVE CONFIGURATION</button></div>
    </div>
  </div>
</div>

<div class=""hotfix-modal stack-discard-modal"" id=""stackSizeDiscardModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""stackSizeDiscardTitle"" onclick=""stackSizeDiscardBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""stackSizeDiscardTitle"">DISCARD STACK SETTINGS?</strong><span>UNSAVED LOCAL CONFIGURATION</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"">Your multiplier changes have not been saved. Keep editing or restore the last saved configuration.</p><div class=""hotfix-stop"">DISCARDING DOES NOT CHANGE SCRAP MECHANIC OR THE LAST SAVED PROFILE.</div></div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">No game files are involved.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""stackSizeDiscardKeep"" onclick=""closeStackSizeDiscardConfirm()"">KEEP EDITING</button><button type=""button"" class=""btn hotfix-confirm"" onclick=""discardStackSizeModifierChanges()""><span>!</span>DISCARD EDITS</button></div></div>
  </div>
</div>

<div class=""hotfix-modal stack-discard-modal"" id=""stackSizeDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""stackSizeDangerTitle"" onclick=""stackSizeDangerBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""stackSizeDangerTitle"">REDUCE STACK CAPACITY?</strong><span>INVENTORY SAFETY CHECK</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"" id=""stackSizeDangerText"">Reducing or removing stack multipliers can leave existing inventory slots above their new limit.</p><div class=""hotfix-stop"">SPLIT OVERSIZED STACKS IN PLAYER INVENTORIES, HOTBARS, CHESTS, MACHINES, AND SAVED CREATIONS FIRST.</div><div class=""cannon-danger-ack""><label><input type=""checkbox"" id=""stackSizeDangerAck"" onchange=""updateStackSizeDangerConfirm()"" /><span class=""cannon-danger-box""></span><span>I CHECKED AND SPLIT OVERSIZED STACKS.</span></label></div></div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel leaves game files unchanged.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""stackSizeDangerCancel"" onclick=""closeStackSizeDanger()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""stackSizeDangerConfirm"" onclick=""confirmStackSizeDanger()"" disabled><span>!</span>APPLY CAPACITY CHANGE</button></div></div>
  </div>
</div>

<div class=""hotfix-modal dependency-modal"" id=""dependencyModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""dependencyTitle"" onclick=""dependencyBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""hotfix-alert""><span>!</span></div>
      <div class=""hotfix-title""><strong id=""dependencyTitle"">DEPENDENCY CHANGE REQUIRED</strong><span id=""dependencyKicker"">DUAL-FLUID PATCH COORDINATOR</span></div>
    </div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"" id=""dependencyIntro"">This action changes two linked secret mods.</p>
      <ul class=""hotfix-checks"">
        <li id=""dependencyFirstChange"">The required dependency will be changed first.</li>
        <li id=""dependencySecondChange"">The requested cannon patch will be changed second.</li>
        <li>Both operations create checksum-verified backups and roll back together if either one fails.</li>
      </ul>
      <div class=""hotfix-stop"">SCRAP MECHANIC MUST BE COMPLETELY CLOSED BEFORE CHANGING THESE PATCHES.</div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"">One Windows administrator request covers the complete dependency operation.</div>
      <div class=""hotfix-buttons"">
        <button type=""button"" class=""btn"" onclick=""closeDependencyConfirm()"">CANCEL</button>
        <button type=""button"" class=""btn hotfix-confirm"" id=""dependencyConfirmButton"" onclick=""confirmDependencyChange()""><span>!</span>CONFIRM CHANGES</button>
      </div>
    </div>
  </div>
</div>

<div class=""onboard-modal"" id=""onboardModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""onboardTitle"">
  <div class=""onboard-dialog"">
    <div class=""onboard-hazard""></div>
    <div class=""onboard-main"">
      <div class=""onboard-mark""><span>?</span></div>
      <div class=""onboard-copy"">
        <div class=""onboard-kicker"">FIRST START &middot; RECOVERY ASSISTANT</div>
        <h2 id=""onboardTitle"">WOULD YOU LIKE A QUICK TUTORIAL?</h2>
        <p>An interactive tour will show you how to choose the correct world, inspect raids and loose items, make a safe backup-first repair, and use the temporary game hotfix.</p>
      </div>
    </div>
    <div class=""onboard-preview"">
      <div>No technical knowledge required</div>
      <div>Nothing is changed during the tour</div>
      <div>Replay it anytime from Help</div>
    </div>
    <div class=""onboard-actions"">
      <p><b>Important:</b> Scrap Mechanic must be closed before ScrapLab opens a world save.</p>
      <div><button type=""button"" class=""btn"" onclick=""declineTutorial()"">NOT NOW</button><button type=""button"" class=""btn btn-primary"" id=""onboardStart"" onclick=""acceptTutorial()"">START TUTORIAL</button></div>
    </div>
  </div>
</div>

<div class=""help-modal"" id=""helpModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""helpTitle"" onclick=""helpBackdropClick(event)"">
  <div class=""help-dialog"">
    <div class=""help-hazard""></div>
    <div class=""help-head"">
      <div class=""help-emblem"">?</div>
      <div class=""help-heading""><strong id=""helpTitle"">SCRAP LAB FIELD MANUAL</strong><span>WORLD INSPECTION &middot; PERFORMANCE &middot; RECOVERY &middot; MOD WORKSHOP</span></div>
      <button type=""button"" class=""help-close"" title=""Close help"" aria-label=""Close help"" onclick=""closeHelp()"">&times;</button>
    </div>
    <div class=""help-body"" id=""helpBody"">
      <div class=""help-quick"">
        <div class=""help-step""><b>01</b><span>Close Scrap Mechanic completely.</span></div>
        <div class=""help-step""><b>02</b><span>Select the correct Survival world.</span></div>
        <div class=""help-step""><b>03</b><span>Analyze raids, then scan loose items if needed.</span></div>
        <div class=""help-step""><b>04</b><span>Repair only after checking the results.</span></div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">CHOOSING AND ANALYZING A WORLD</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>AUTOMATIC SAVE LIST</b><p>ScrapLab searches every Scrap Mechanic <strong>User_*</strong> Survival folder and puts the newest saves first. Check the world name, date, size, and user folder before continuing.</p></div>
          <div class=""help-item""><b>BROWSE</b><p>Use Browse only when the save is not listed automatically. Choose the world’s normal <strong>.db</strong> file, not a backup file.</p></div>
          <div class=""help-item""><b>ANALYZE WORLD</b><p>This read-only check validates SQLite health and decodes the raid manager. Loose pickups stay unloaded until you choose <strong>Scan Loose Items</strong>.</p></div>
          <div class=""help-item""><b>LIVE-SAVE SAFETY LOCK</b><p>If Scrap Mechanic is running, world controls lock. A second native check happens immediately before SQLite opens, preventing stale or fast clicks from reaching the live database.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">OFFLINE WORLD MAP</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>EXPLORE A SAVE</b><p>Close Scrap Mechanic and select a Survival save. The map reads it locally and uses installed game art. The first scan can take tens of seconds. Detail continues to load as you explore. The map shows saved positions and raid information. It cannot track live players.</p></div>
          <div class=""help-item""><b>SWITCH WORLDS</b><p>Click the world name or press W. Try a name, D3 for depth, L2 for a lab or WH2 F1 for a warehouse floor. Enter Cell 7, -2 to find entrances in that Overworld cell. Select a portal for saved exits. Back or Alt + Left restores your view. Each world remembers its layers and height until the map closes.</p></div>
          <div class=""help-item""><b>NAVIGATE AND FIND</b><p>Drag or use arrow keys to pan the map. The wheel or +/− zooms. Click to select, double-click to focus, F to frame and Escape to clear. Home frames the world. Search names, parts or signed cell and metre coordinates. The emblem or F3 toggles debug tooltips and statistics.</p></div>
          <div class=""help-item""><b>LOOK UNDERGROUND</b><p>Open the vertical view menu to jump to an entrance, lift, room, key location or level. Cutaway hides the ceiling. Slice isolates a band. Full shows all heights. Survey marks solid voxel terrain. Click rock to inspect it. Adjust height with the slider, the Z field or Page Up and Page Down.</p></div>
          <div class=""help-item""><b>INSPECT IN 3D</b><p>Left drag orbits. Right, middle or Shift-drag pans. Q/E rotates and R/T tilts. N or the compass resets north. C toggles wall avoidance. L opens lighting controls. Select a saved unit to inspect its model when available.</p></div>
          <div class=""help-item""><b>READ THE COVERAGE</b><p>Only worlds recorded in the save are listed. Some exits have no saved destination. The coverage panel flags missing data. Procedural ore edges, animation and lighting are approximations. Unsupported models retain fallbacks. New sessions start fresh with Landmarks optional and saved beacons in their game colors.</p></div>
          <div class=""help-item""><b>LOCAL BROWSER LINK</b><p>Use Open in Browser to copy a local link. Keep the desktop map window open. Minimizing works. Tabs share one scan with independent views. A loaded tab can retain its scene when disconnected. Once the window closes, open a new link from ScrapLab.</p></div>
          <div class=""help-item""><b>REBUILD MAP CACHE</b><p>Close every World Map window first. Clearing removes generated map files; reopening rebuilds them from the save and installed game. Saves, patches, settings and unknown files are retained.</p><button type=""button"" class=""btn"" onclick=""clearMapCache()"">CLEAR MAP CACHE</button></div>
          <div class=""help-item""><b>LOCAL DIAGNOSTICS</b><p>Export app version, cache schema/size and game availability. The report excludes save names, paths, Steam IDs, coordinates and browser-session links. Nothing is uploaded.</p><button type=""button"" class=""btn"" onclick=""exportMapDiagnostics()"">SAVE DIAGNOSTICS</button></div>
          <div class=""help-item""><b>INSTALLATION AND UPDATES</b><p>Keep the complete ZIP contents together, including WorldMap and WebView2 libraries. Versions before 2.15 need one complete-ZIP upgrade. Later automatic updates replace the full bundle. If interrupted, reopen ScrapLab or run ScrapLab.Updater.exe; keep the recovery folder until it succeeds.</p></div>
          <div class=""help-item""><b>MISSING WEBVIEW2 RUNTIME</b><p>If the embedded map cannot start, use its Open in Browser fallback while leaving that window open, or install Microsoft Edge WebView2 Runtime. Missing bundled files require extracting the complete ScrapLab ZIP again.</p></div>
        </div>
        <div id=""mapMaintenanceStatus"" class=""help-status"" role=""status""></div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">LOOSE WORLD ITEMS</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>OPTIONAL SCAN</b><p>Click <strong>Scan Loose Items</strong> after analyzing a world. Pickups are then ordered by value and shown with their real Scrap Mechanic icon, stack quantity, world, coordinates, and remaining lifetime.</p></div>
          <div class=""help-item""><b>ITEM TOTALS</b><p>Open <strong>Item Totals</strong> for one combined quantity per item type, plus unique-item, loose-stack, and expired-stack totals.</p></div>
          <div class=""help-item""><b>VALUE ORDER</b><p>Progression and quest items rank first. Crafted parts use the installed game's recipe ingredients; consumables, crops, materials, common objects, and unknown modded items receive safe category fallbacks.</p></div>
          <div class=""help-item""><b>WHAT IS NOT LISTED</b><p>Placed blocks, vehicle parts, player inventories, containers, quest reward objects, and loot attached to scenery are not treated as ordinary loose pickups.</p></div>
          <div class=""help-item""><b>REMOVE ONE</b><p>Use <strong>Remove Item</strong> on a card to delete only that pickup's harvestable entity and matching Lua-storage row.</p></div>
          <div class=""help-item""><b>CLEANUP OPTIONS</b><p><strong>Clear Expired</strong> removes only pickups marked Pending World Cleanup. <strong>Clear All Dropped Items</strong> removes every safely decoded loose pickup shown. Unreadable or ambiguous records are always skipped.</p></div>
          <div class=""help-item""><b>EXPIRY TIMER</b><p>Normal loose loot lasts one in-game hour. The displayed countdown is calculated from the saved game tick; it advances only while the world is running.</p></div>
          <div class=""help-item""><b>BACKUP AND VERIFICATION</b><p>Every cleanup option creates a timestamped verified backup, uses one SQLite transaction, preserves raid storage, and re-analyzes the edited save before reporting success.</p></div>
        </div>
        <div class=""help-danger""><b>REMOVAL IS A REAL SAVE EDIT.</b> Confirm the correct world and item first. Keep the generated backup until the world has loaded and saved normally.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">WORLD CREATION CLEANER</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>CREATIONS + WORLD OBJECTS</b><p>The scanner groups physical bodies joined by bearings, pistons, and joints, then catalogs registered Harvestable environment objects. It counts placed blocks, wedges, and parts; inventory contents are reported only as a loss warning.</p></div>
          <div class=""help-item""><b>ON-DEMAND OFFLINE SCAN</b><p>Close Scrap Mechanic, analyze the save, then choose <strong>Scan Creations</strong>. Results cover every stored world without loading all raw shape data into the interface.</p></div>
          <div class=""help-item""><b>CLASSIFICATION SAFETY</b><p>Player builds, uncertain physical groups, salvage, and environment objects are visible by default. Environment records are read-only; uncertain physical groups require individual review. Confirmed progression structures are permanently locked.</p></div>
          <div class=""help-item""><b>SALVAGE &amp; ENVIRONMENT</b><p>Haybot spines, resource cores, broken tree and stone parts, voxel chunks, fossils, and robot debris are exposed as physical salvage. Trees, rocks, farmables, fences, props, and other Harvestables can be audited without being made deletable.</p></div>
          <div class=""help-item""><b>SEARCH AND FILTERS</b><p>Filter by object family, world, class, physics, block or part count, storage, unknown UUIDs, or contained item. Build Cleanup Set from Filters always excludes protected, environment, and uncertain records.</p></div>
          <div class=""help-item""><b>STORED ITEM LOSS</b><p>Removing a chest or machine removes its attached inventory records. Non-empty storage requires a second explicit acknowledgement before deletion can start.</p></div>
          <div class=""help-item""><b>DROPPED ITEMS ARE SEPARATE</b><p>The creation cleaner handles placed physical bodies and loose physical parts. Ordinary dropped inventory pickups remain exclusively in the Dropped Items scanner below it.</p></div>
          <div class=""help-item""><b>STALE-SAVE PROTECTION</b><p>The scan is bound to the save path, size, timestamp, version, and SHA-256. If anything changes before cleanup, ScrapLab rejects the operation and requires a new scan.</p></div>
          <div class=""help-item""><b>BACKUP-FIRST TRANSACTION</b><p>ScrapLab verifies a timestamped database backup, deletes the proven dependency closure in one SQLite transaction, checks for unexpected orphans, then reopens the save read-only.</p></div>
        </div>
        <div class=""help-danger""><b>CREATION CLEANUP CANNOT BE UNDONE IN GAME.</b> Inspect the item list and storage warning carefully. Keep the verified backup until the edited world loads and saves normally.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">UNDERSTANDING RAID DIAGNOSTICS</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>DATABASE HEALTH / SAVE VERSION</b><p><strong>Healthy</strong> means SQLite passed its integrity check. Unsupported legacy saves are never edited.</p></div>
          <div class=""help-item""><b>TIER, THREAT, AND STATE</b><p>Tier shows raid difficulty. Threat shows raid progress. State and timing values help identify a raid that stopped advancing.</p></div>
          <div class=""help-item""><b>ENEMIES AND CROPS</b><p>Planned enemies show the raid composition. Stored crop references show what originally contributed to the raid calculation.</p></div>
          <div class=""help-item""><b>PERMANENT RAID WARNING</b><p>A likely stuck raid is flagged when saved crop references no longer match live harvestables while the raid record remains active.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">RESOLVE &amp; CLEAR RAIDS — SAVE REPAIR</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>WHAT IT CHANGES</b><p>It first releases the exact growing crops registered to the stored raids, then removes the base-game raid-manager record in the same transaction.</p></div>
          <div class=""help-item""><b>WHAT IT LEAVES ALONE</b><p>Inventories, builds, quests, players, containers, terrain, and unrelated script data are not edited.</p></div>
          <div class=""help-item""><b>BACKUP FIRST</b><p>A timestamped copy is created beside the save and verified before repair. The repaired database must also pass a final integrity check.</p></div>
          <div class=""help-item""><b>ORPHANED CROPS</b><p>If an older Raid Rescue build removed a raid without releasing its crops, Repair Orphaned Crops safely releases only crops no longer referenced by an active raid.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; BACKUPS AND REMOVAL</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>ADAPTIVE GAME UPDATES</b><p>After Steam updates the game, close Scrap Mechanic and reapply the mods your save uses before opening it. Use Update or re-enable each one. ALL MODS enables every compatible gameplay mod. Check Stack Size Modifier, Developer Commands and Map Link separately. ScrapLab checks affected files and stops if it finds an unknown edit.</p></div>
          <div class=""help-item""><b>ALL MODS CONTROL</b><p>The compact three-state switch beside catalog search installs or updates compatible gameplay patches with one administrator approval. Mixed means compatible work remains; the skipped badge counts blocked mods without stopping safe independent patches.</p></div>
          <div class=""help-item""><b>MANUAL MODS STAY MANUAL</b><p>All Mods never installs, updates, removes, or changes Developer Commands or Stack Size Modifier. Bulk removal leaves both untouched, keeps the Patch Bay armed, and stops before later removals if any restoration fails.</p></div>
          <div class=""help-item""><b>PROTECTED CODE</b><p>Formatting or comments inside required code block the patch. Unrelated updated code elsewhere is preserved. The normal cumulative raid/fertilizer hotfix remains strictly version-locked.</p></div>
          <div class=""help-item""><b>HYBRID RESTORATION</b><p>Unchanged adaptive installs restore their exact pre-install bytes. If unrelated edits were added later, ScrapLab removes only its intact snippets. Edited, duplicated, or partial patch snippets block removal safely.</p></div>
          <div class=""help-item""><b>HOTFIX INDEPENDENCE</b><p>Chemical Fertilizer removal restores the exact state from before that mod. If the separate cumulative fertilizer hotfix was installed, that normal hotfix remains installed.</p></div>
          <div class=""help-item""><b>BLOCKED STATES</b><p><strong>Required Code Changed</strong>, <strong>Other Modification Detected</strong>, and <strong>Partial Patch</strong> identify unsafe files without writing. Steam Verify can restore official files, but changed protected features may require a ScrapLab update.</p></div>
          <div class=""help-item""><b>ACTIVE STATE VS. RECOVERY HISTORY</b><p>Active uninstall receipts are separate from timestamped Game Backups. Deleting old recovery history cannot change whether a mod is installed or installable. ScrapLab keeps the two newest verified backups for each install, remove, configure, update, or receipt-repair action.</p></div>
          <div class=""help-item""><b>STEAM VERIFY RECONCILIATION</b><p>When Steam cleanly replaces a mod, ScrapLab retires the old receipt before reinstalling and keeps only a bounded save-risk warning. Shared custom-icon state migrates automatically and can rebuild its managed transparent tiles without trusting stale backup history.</p></div>
          <div class=""help-item""><b>UNKNOWN FOLDERS ARE SAFE</b><p>Backup cleanup recognizes only ScrapLab and legacy Raid Rescue timestamped secret-mod folders. Other folders and manual backups are never removed.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; STACK SIZE MODIFIER</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>FOUR INDEPENDENT TYPES</b><p>Set Blocks, Interactives, Parts, and Consumables from 1&times; through 20&times;. Global is a bulk preset; changing one category creates a custom mix without changing the others.</p></div>
          <div class=""help-item""><b>COMPLETE REGISTERED CATALOG</b><p>ScrapLab follows blockList, wedgeList, and partList through the Data and Survival registries, including ChallengeData overrides and compatible ScrapLab items installed later. Visible tools and hidden engine shapes are validated exemptions.</p></div>
          <div class=""help-item""><b>MISSING LIMITS</b><p>A registered shape with no <strong>stackSize</strong> field uses Scrap Mechanic's vanilla five-item capacity. The one-item API fallback applies only to unknown UUIDs and tools. ScrapLab multiplies the real five-item baseline and removes its added field during verified restoration.</p></div>
          <div class=""help-item""><b>NO COMPOUNDING</b><p>Every configuration update starts from the recorded original value, not the currently multiplied value. Final limits are capped at the engine-safe maximum of 65,535.</p></div>
          <div class=""help-item""><b>OPTIONS VS. UPDATE</b><p>Saving Options changes only ScrapLab's local profile and works while the game is open. Close the game and press <strong>Update</strong> on the card to apply a changed profile.</p></div>
          <div class=""help-item""><b>SAFE RESTORATION</b><p>Original numbers are restored and ScrapLab-added fields are removed without rewriting unrelated JSON changes. Edited managed values block the operation before any write.</p></div>
        </div>
        <div class=""help-danger""><b>SPLIT OVERSIZED STACKS FIRST.</b> Before lowering multipliers or disabling the mod, split inventory, hotbar, chest, machine, and creation stacks so every stack fits the lower limits.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; FULL-SPEED CARRYING</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>HAND-CARRIED OBJECTS</b><p>Crates, resource pieces, warehouse objects, and other carry items no longer force walking speed. Hold the normal Sprint key to run while carrying them.</p></div>
          <div class=""help-item""><b>LIFT-HELD CREATIONS</b><p>Selecting a creation with the Lift no longer blocks sprinting. Lift placement, rotation, and every original safety rule remain unchanged.</p></div>
          <div class=""help-item""><b>NATIVE ANIMATIONS</b><p>ScrapLab activates Scrap Mechanic's built-in first- and third-person carry sprint animations for each carry pose instead of replacing the player controller.</p></div>
          <div class=""help-item""><b>OTHER SLOWDOWNS STAY</b><p>Crouching, water, chemical goop, damage states, and any other non-carry movement rules still work normally. The mod changes only the two carry sprint blocks.</p></div>
          <div class=""help-item""><b>MULTIPLAYER</b><p>The sprint restriction is client-side, so each player who wants Full-Speed Carrying must enable the mod in their own Scrap Mechanic installation.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; BETTER ENGINES</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>ELECTRIC POWER</b><p>Every active Electric Engine gear uses 10,000 power instead of 1,000. The original 13-step speed curve and each engine level's available gear count stay unchanged.</p></div>
          <div class=""help-item""><b>LEVEL-5 EFFICIENCY</b><p>Level-5 Electric Engines receive 40,250 points per battery. Level-5 Gas Engines receive the equivalent 40,250 points per fuel item.</p></div>
          <div class=""help-item""><b>WHAT STAYS ORIGINAL</b><p>Gas-engine power, lower-level fuel efficiency, bearing limits, upgrades, controls, and saved engine settings are not changed.</p></div>
          <div class=""help-item""><b>GAME UPDATES</b><p>Both engine tables must pass exact protected-code checks. If Steam changes either required table, ScrapLab blocks the operation before writing either file.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; BETTER FREEZER &amp; BEEHIVE</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>WATER CONTAINER INPUT</b><p>Connect one Water Container directly to a Freezer with the Connect Tool. Connected water is consumed first; water placed inside the Freezer remains the fallback supply.</p></div>
          <div class=""help-item""><b>FOUR TIMES FASTER</b><p>Freezers complete a 20-ice batch every 21.6 seconds. Beehives produce one beeswax every 43.2 seconds. Ingredient costs remain one water or one pigment flower.</p></div>
          <div class=""help-item""><b>FIVE INPUT SLOTS</b><p>Freezers and Beehives placed after installation receive five filtered 20-item input slots. Already-placed machines keep their existing one-slot container.</p></div>
          <div class=""help-item""><b>LARGER OUTPUT BUFFER</b><p>Finished storage increases to 2,500 ice and 100 beeswax. Finished items remain in the original floating pickup output rather than occupying input slots.</p></div>
          <div class=""help-item""><b>SAFE REMOVAL</b><p>No UUIDs change. Five-slot containers created by the mod remain five slots in that save after removal, and output above vanilla limits remains collectable before vanilla production resumes.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; RAID DETECTOR</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>HOW TO GET IT</b><p>Buy Raid Detectors repeatedly from the unlocked Hideout Trader. Each detector costs four Caged Farmers taken through the Hideout vacuum system.</p></div>
          <div class=""help-item""><b>256-METER RAID SCAN</b><p>The detector checks a true 3D sphere around itself. Its logic output stays on whenever a scheduled or active raid in the same world has a center within 256 meters.</p></div>
          <div class=""help-item""><b>LOGIC AUTOMATION</b><p>Connect the detector output to engines, controllers, lights, alarms, doors, or defenses. Definition 3 synchronizes Boolean logic and numeric power so every native consumer receives the same state within about 0.25 seconds.</p></div>
          <div class=""help-item""><b>BEACON HOUSING</b><p>The part reuses Scrap Mechanic's official beacon model without creating a map marker, opening the beacon menu, or playing its alarm sound. The beacon UV animation runs only while a raid is detected.</p></div>
          <div class=""help-item""><b>TRANSPARENT ICON UPDATE</b><p>Older verified installations may show an Update action. It safely replaces only the managed 96x96 atlas tile to remove the old blue background; it does not unregister the detector.</p></div>
          <div class=""help-item""><b>RAID LOGIC FIX</b><p>The definition-2 update repairs the detector's server-side world lookup. Existing detectors then stay on through the scheduled countdown and active attack without being removed or replaced.</p></div>
          <div class=""help-item""><b>SAVE-SENSITIVE REMOVAL</b><p>Remove every Raid Detector from worlds, inventories, containers, and lifts, then save and close the game before disabling the mod.</p></div>
          <div class=""help-item""><b>AFTER A STEAM UPDATE</b><p>If Steam removes any registration, ScrapLab reports <strong>Reinstall Required - Save Part at Risk</strong>. Reinstall before opening a world that may contain a detector.</p></div>
        </div>
        <div class=""help-danger""><b>CUSTOM PART UUID.</b> Disabling the mod while a Raid Detector still exists can remove the part or prevent an affected world from loading correctly.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; TREE SAPLINGS</div>
        <div class=""help-grid""><div class=""help-item""><b>FOUR TREE FAMILIES</b><p>Small grows birch, Medium grows leafy trees, Pine grows the game's medium spruce family, and Large grows full-size pine. Pine uses Medium's 7-minute growth, spacing, and mature scale.</p></div><div class=""help-item""><b>SAFE TERRAIN PLACEMENT</b><p>In inventory, in hand and when placed as an item, each sapling comes in a nursery bag. Plant on Soil Bag-compatible terrain to see a rooted preview and grow the tree directly in soil. Slope, neighboring trees and saplings, buildings, terrain assets, roofs, and required growing space are checked before an item is consumed.</p></div><div class=""help-item""><b>FERTILIZE OR UPROOT</b><p>One fertilizer runs remaining growth at 2.5&times; speed. Look at a planted sapling to see its type and growth status. Press E to uproot it. It stays planted if your inventory is full.</p></div><div class=""help-item""><b>GROW ALL COMMAND</b><p>With updated Developer Commands installed, <strong>/growalltree</strong> matures every loaded planted sapling in your current world. Obstructed saplings wait safely for clear space.</p></div><div class=""help-item""><b>MATURE BUT BLOCKED</b><p>A mature sapling waits safely when a roof, creation, character, unit, or terrain obstruction occupies its tree envelope, then grows after the space clears.</p></div><div class=""help-item""><b>DROPS &amp; TRADES</b><p>Each whole native crown rolls once. Spruce crowns drop Pine Saplings and leafy crowns drop Medium Saplings. Normal falls have an 80% first-drop chance and hammer falls guarantee it. Deliver packed tomato crates to the Hideout. Five Small Saplings cost 1 crate, five Medium or Pine cost 2, and five Large cost 3. No caged farmer is required.</p></div><div class=""help-item""><b>SAFE REMOVAL</b><p>Remove all sapling items and every planted sapling before disabling. Fully grown native trees no longer depend on ScrapLab and remain safe.</p></div></div>
        <div class=""help-danger""><b>CUSTOM ITEM AND HARVESTABLE UUIDS.</b> Do not disable Tree Saplings while sapling items or planted saplings still exist in a save.</div>
      </div>
    <div class=""help-section"">
     <div class=""help-section-title"">SUPER SECRET MODS &mdash; AERODYNAMIC WINGS</div>
     <div class=""help-grid"">
      <div class=""help-item""><b>BUILD A MATCHED PAIR</b><p>Find the wings after Thruster Level 1 in a full Craftbot. Each is one block wide. Lengths run 1, 2, 4 or 6 blocks along the arrow. Attach either side edge to the frame. Rotate until both arrows face forward and the marked faces point up.</p></div>
      <div class=""help-item""><b>CHOOSE A PROFILE</b><p>Standard (3&deg;) and High-Lift (6&deg;) give gentle lift. Symmetric (0&deg;) stays neutral when level. Turn it upright for a fin or mount it on a bearing for control.</p></div>
      <div class=""help-item""><b>TRY A FIXED ANGLE</b><p>Try two 15&deg; singles first. The 30&deg; and 45&deg; versions lift harder and slow you down more in level flight. Air moving along the face adds no drag. Submerged sections switch off.</p></div>
      <div class=""help-item""><b>PAUSE OR RESUME</b><p>With the game closed, PAUSE stops lift and drag while preserving all wing items, collisions and recipes. RESUME turns flight back on. Use matching versions and settings on the host and every client.</p></div>
     </div>
     <div class=""help-danger""><b>BACK UP YOUR WORLDS.</b> Before removing the mod, clear every wing from creations, inventories, storage, loose items, lifts and Craftbot queues. Keep it installed while any save uses wings.</div>
    </div>
    <div class=""help-section"">
     <div class=""help-section-title"">SUPER SECRET MODS &mdash; BETTER CRAFTING</div>
     <div class=""help-grid"">
      <div class=""help-item""><b>DECORATIVE PARTS</b><p>Check the Craftbot for the new batch sizes and costs on 61 decorative recipes, including small pipe fittings. The same materials are used. Larger and sturdier pieces still cost more.</p></div>
      <div class=""help-item""><b>RECYCLE TOTEBOT HEADS</b><p>Find four Scrap Metal Block recipes after the Totebot statues in a full Craftbot. Choose the row showing Bass, Percussion, Synth Voice or Blip. One head makes five blocks in five seconds before speed bonuses.</p></div>
      <div class=""help-item""><b>EXISTING WORLDS</b><p>Finish queued jobs before switching. Use UPDATE on an older Better Crafting install to add recycling. Disabling restores original quantities and removes the four conversions.</p></div>
      <div class=""help-item""><b>KEEP YOUR FAVORITES</b><p>Recycling is optional. You can still use the same heads to craft the Synth and Totebot statues. All existing unlocks and crafting times stay the same.</p></div>
     </div>
    </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; WIRELESS VACUUM PIPE</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>HOW TO GET IT</b><p>The default-unlocked Craftbot recipe sits beside the ordinary Vacuum Pipe and produces two Wireless Vacuum Pipes in 30 seconds from two Vacuum Pipes, two Component Kits, and four Circuit Boards.</p></div>
          <div class=""help-item""><b>PAINT IS THE CHANNEL</b><p>Paint endpoints the same color to join them. Different colors remain isolated, and repainting moves an endpoint to its new channel without replacing the part.</p></div>
          <div class=""help-item""><b>LINK MODE</b><p>Same-color Links share storage. Machines try local containers first. Each Link starts with <strong>Auto Send</strong> on, so overflow can reach other linked networks.</p></div>
          <div class=""help-item""><b>KEEP PUMP OUTPUT LOCAL</b><p>Open the pipe beside the pump, choose <strong>Link</strong> and switch <strong>Auto Send</strong> off. This stops pumps and other machines from sending through that pipe. Incoming items, on-demand pulls and manual deposits still work. Check for other exits if the pump has multiple links.</p></div>
          <div class=""help-item""><b>SEND / RECEIVE</b><p>Receive-side machines can pull supplies from matching Send storage. Producer machines on Send&mdash;including water pumps&mdash;can place output into matching Receive storage. Native local containers remain first priority.</p></div>
          <div class=""help-item""><b>SAFE TRANSFER SCOPE</b><p>Send and Receive default to <strong>Direct Container Only</strong>: only a container touching that endpoint can be drained or filled. Toggle it to <strong>Entire Pipe Network</strong> only when you intentionally want every attached container eligible.</p></div>
          <div class=""help-item""><b>CROSS-WORLD ROUTING</b><p>Channels work between the overworld and underground worlds. ScrapLab loads only required endpoint cells, shares handles, and stops new remote routes at the 64-cell safety limit.</p></div>
          <div class=""help-item""><b>OPTIONAL LOGIC INPUT</b><p>No logic connection means enabled. A connected ON signal enables the endpoint; OFF disables it without deleting its saved identity or channel.</p></div>
          <div class=""help-item""><b>STATUS PANEL</b><p>Interact with the part to choose Link, Send, or Receive and review its channel, matching endpoints, connected worlds, and routing state.</p></div>
          <div class=""help-item""><b>BACKPRESSURE SAFETY</b><p>Empty Send networks and full or filtered Receive networks consume nothing. Transfers use fresh endpoint checks and one native container transaction.</p></div>
          <div class=""help-item""><b>PERFORMANCE &amp; READINESS</b><p>ScrapLab loads remote cells on demand. Machines refresh their routes when you change Auto Send or when requested storage becomes ready.</p></div>
          <div class=""help-item""><b>AFTER A STEAM UPDATE</b><p>If Steam removes required registrations, reinstall before loading a world that may contain the part whenever ScrapLab reports <strong>Reinstall Required - Save Part at Risk</strong>.</p></div>
          <div class=""help-item""><b>SAVE-SENSITIVE REMOVAL</b><p>Remove every pipe from all worlds, inventories, hotbars, containers, Lifts, and saved creations, save each world, and close the game before disabling.</p></div>
        </div>
        <div class=""help-danger""><b>PERMANENT CUSTOM UUID.</b> Disabling the mod, running Steam Verify, or allowing Steam to overwrite its registrations while a Wireless Vacuum Pipe still exists can remove the part or prevent an affected save from loading.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; NETWORK STORAGE CHEST</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>HOW TO GET IT</b><p>Find the recipe with ScrapLab's pipes beside the ordinary Vacuum Pipe. It uses one piped Small Chest, ten Component Kits, and twenty Circuit Boards and takes 30 seconds.</p></div>
          <div class=""help-item""><b>TYPE FILTER &amp; SORT</b><p>The type control uses the same colored categories as item slots. TYPE sort groups blocks, interactives, parts, tools, and consumables, then sorts every group by name.</p></div>
          <div class=""help-item""><b>LOCAL OR WIRELESS VIEW</b><p>The compact source button cycles Both, Local, and Wireless. It changes only which catalog cards are visible; it never restricts or silently chooses a transfer direction.</p></div>
          <div class=""help-item""><b>ONE STORAGE CATALOG</b><p>Open the terminal to browse every reachable input container. Search and sort the catalog, then use Take controls to withdraw safely from one or several source chests.</p></div>
          <div class=""help-item""><b>THREE-SLOT ROUTING TRAY</b><p>Click a player-inventory card to stage that complete slot stack. The two-slot-wide control selects Smart Sort or Nearest mode.</p></div>
          <div class=""help-item""><b>SMART OR NEAREST</b><p>Smart Sort groups exact items and matching item families. Turn it off to use the closest compatible same-world chest with an empty slot; cross-world destinations are considered afterward.</p></div>
          <div class=""help-item""><b>MOVE BETWEEN NETWORKS</b><p>Select an item and use <strong>To Local</strong> or <strong>To Wireless</strong> to move up to one stack explicitly. Mixed items enable both directions. Wireless sources may combine partial stacks across worlds, while the current Smart Sort setting chooses the best eligible destination.</p></div>
          <div class=""help-item""><b>WIRELESS SUPPORT</b><p>With Wireless Vacuum Pipe installed, the catalog and sorter respect Link, Send, Receive, direct-only, full-network, and cross-world routes. Without it, the terminal remains fully usable on local pipes.</p></div>
          <div class=""help-item""><b>LIVE MACHINE ACTIVITY</b><p>Craftbots, loop crafting, and pumps refresh in the background. Unchanged indexes are discarded, changed totals are grouped into smooth updates, and unrelated machine activity does not lock the Take controls.</p></div>
          <div class=""help-item""><b>CONFLICT-RESISTANT WITHDRAWALS</b><p>The host targets live item slots and lets Scrap Mechanic's atomic transaction decide the transfer. Unrelated chest changes are ignored; short item or route conflicts retry automatically without duplicating anything.</p></div>
          <div class=""help-item""><b>AFTER A STEAM UPDATE</b><p>If Steam removes a required registration, reinstall before opening a world containing the terminal when ScrapLab reports <strong>Reinstall Required - Save Part at Risk</strong>.</p></div>
          <div class=""help-item""><b>SAVE-SENSITIVE REMOVAL</b><p>Empty every deposit tray, remove every terminal from worlds and inventories, save all affected worlds, and close Scrap Mechanic before disabling.</p></div>
        </div>
        <div class=""help-danger""><b>PERMANENT CUSTOM UUID.</b> Removing the patch while a Network Storage Chest still exists can remove the part or prevent an affected save from loading correctly.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; BETTER PLASMA DRILLS</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>TWO ADVANCED LEVELS</b><p>Upgrade level 3 to level 4 for 25 Component Kits, then level 4 to level 5 for 50. Level 4 has 5 speed, 40 range, and 6,000 battery points; level 5 has 10 speed, 75 range, and 12,000 points.</p></div>
          <div class=""help-item""><b>LARGER TUNNELS</b><p>Level 4 unlocks radius settings 5, 6, and 7. Level 5 unlocks 8, 9, and 10. Terrain updates run every three ticks at level 4 and every two ticks at level 5.</p></div>
          <div class=""help-item""><b>MATERIAL COMPATIBILITY</b><p>Both advanced drills retain level-3 material capability, avoiding unsupported Mining Manager levels while improving actual excavation speed.</p></div>
          <div class=""help-item""><b>UNIT DAMAGE</b><p>Levels 1 through 5 deal 20, 30, 50, 100, and 300 damage per second while the powered beam directly touches any unit-backed creature.</p></div>
          <div class=""help-item""><b>DAMAGE UPDATES</b><p>If an older installation is intact, use <strong>Update</strong> in the Patch Bay. ScrapLab upgrades it atomically without removing the advanced drill UUIDs.</p></div>
          <div class=""help-item""><b>SAVE-SENSITIVE REMOVAL</b><p>Remove or downgrade every advanced drill and save each world before disabling this mod or verifying game files.</p></div>
          <div class=""help-item""><b>AFTER A STEAM UPDATE</b><p>Reinstall the mod before loading a world that may contain advanced drills whenever ScrapLab reports <strong>Reinstall Required - Save Parts at Risk</strong>.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; REVIVAL BUFF RECOVERY</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>REVIVAL BAGUETTES ONLY</b><p>When a knocked-out player is revived with a real Revival Baguette, every active food buff they held at the moment of knockout returns with them.</p></div>
          <div class=""help-item""><b>ALL FOOD BUFFS</b><p>The exact pizza and veggie-burger perk set is preserved, including maximum health, hammer speed, fall protection, and high jump. No random replacement buff is granted.</p></div>
          <div class=""help-item""><b>NORMAL RESPAWNS STAY NORMAL</b><p>Choosing a normal respawn or using a forced revival still clears the recovery snapshot. Buffs cannot leak into a later life or an unrelated revival.</p></div>
          <div class=""help-item""><b>MULTIPLAYER SAFE</b><p>The host records each player independently. A player who disconnects while knocked out can reconnect and still receive their own saved buffs when revived with a baguette.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS &mdash; DEVELOPER COMMANDS</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>HOW TO USE</b><p>Open <strong>Options</strong>, choose an access mode, and install with Scrap Mechanic closed. In a hosted Survival world, open chat and enter a command such as <strong>/unlimited</strong>. Use <strong>/limited</strong> to return to normal inventory rules.</p></div>
          <div class=""help-item""><b>FLIGHT COMMAND</b><p>Enter <strong>/fly</strong>, then use WASD and look where you want to fly. Forward and backward follow your view, including straight up or down. Hold Shift for high-speed flight, and enter <strong>/fly</strong> again to exit.</p></div>
          <div class=""help-item""><b>TREE-SPAWN PROTOTYPE</b><p>Aim at terrain within 100 meters and enter <strong>/spawntree random</strong>, <strong>small</strong>, <strong>medium</strong>, <strong>pine</strong>, or <strong>large</strong>. Medium selects leafy trees; Pine selects the medium spruce family.</p></div>
          <div class=""help-item""><b>GROW PLANTED TREES</b><p>Enter <strong>/growalltree</strong> to mature every loaded planted sapling in your current world. It requires the updated Tree Saplings runtime and keeps every normal obstruction check.</p></div>
          <div class=""help-item""><b>NATIVE CONTROLS</b><p>Noclip reads movement through ScrapLab's hidden input tool and never replaces Scrap Mechanic's camera. Mouse sensitivity and inverted-look preferences stay under the game's control.</p></div>
          <div class=""help-item""><b>SMOOTH, STABLE FLIGHT</b><p>The world-bound player controller uses smooth velocity control instead of constant teleporting. Falling and ragdolling are suppressed while noclip is active; short position steps occur only when crossing solid geometry.</p></div>
          <div class=""help-item""><b>SAFE EXIT</b><p>Noclip refuses to turn off while your exit position overlaps solid terrain, harvestables, or creations. Move into open space and try again so your character cannot be trapped inside geometry.</p></div>
          <div class=""help-item""><b>PERSONAL FLIGHT PROTECTION</b><p>While /fly is active, only that flying player is protected from damage. Other players remain vulnerable, and Scrap Mechanic's separate global /god setting is left unchanged.</p></div>
          <div class=""help-item""><b>HOST ONLY</b><p>The recommended mode registers commands only for the world host. Joined players keep normal Survival controls.</p></div>
          <div class=""help-item""><b>EVERY PLAYER</b><p>Every joined player receives the command list while connected. Use this only with players you completely trust. <strong>/kick</strong> and <strong>/ban</strong> stay host-only.</p></div>
          <div class=""help-item""><b>AVAILABLE TOOLS</b><p>Commands cover items and weapons, god mode, collision-free flight, inventory mode, unit spawning, time controls, player values, aggro, raids, starter kits, and unstuck tools.</p></div>
          <div class=""help-item""><b>NOT SERVER DEV MODE</b><p>ScrapLab does not enable the server-side <strong>g_survivalDev</strong> mode, so normal world spawn points and progression remain active. Every Player mode sends the client permission needed to register commands and may expose other client-only developer behavior during that session.</p></div>
        </div>
        <div class=""help-danger""><b>COMMANDS CAN PERMANENTLY CHANGE YOUR WORLD.</b> Back up important saves before experimenting. In Every Player mode, any joined player can make these changes. ScrapLab verifies and backs up the game script, but it cannot undo effects produced by commands.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SUPER SECRET MODS — DUAL-FLUID CANNON</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>CONNECTING THE CANNON</b><p>Use the Connect Tool to attach one logic source, one Water Container, and one Chemical Container. The three connections may be added in any order.</p></div>
          <div class=""help-item""><b>HOW IT FIRES</b><p>Each OFF-to-ON logic pulse fires every liquid currently available. Water uses the connected container first, then the cannon’s original water-only internal tank.</p></div>
          <div class=""help-item""><b>FERTILIZER DEPENDENCY</b><p>Dual-Fluid Water Cannon requires <strong>Chemical Fertilizer Splash</strong>. ScrapLab can install both together and always removes the cannon before removing that dependency.</p></div>
          <div class=""help-item""><b>EMPTY CONTAINERS</b><p>An empty liquid does not block the other one. With both supplied, one water and one chemical are consumed and their projectiles leave the same muzzle together.</p></div>
        </div>
        <div class=""help-danger""><b>REMOVE CONNECTIONS BEFORE DISABLING.</b> While the cannon mod is still installed, disconnect every Chemical Container from every mounted water cannon, save each affected world, and close the game. Only then disable the cannon mod. Steam Verify or a game update can also restore the original two-input script, so disconnect and save before using either one.</div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">SCRAP LAB UPDATES</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>AUTOMATIC CHECKS</b><p>ScrapLab checks the official GitHub release shortly after startup and every 30 minutes while the app remains open. Network failures stay quiet so save repair is never interrupted.</p></div>
          <div class=""help-item""><b>ONE-CLICK UPDATE</b><p>Choose <strong>Update + Restart</strong> to download the complete official ZIP, verify GitHub's SHA-256 digest and every required file, then replace the app, companions, map interface and dependencies together.</p></div>
          <div class=""help-item""><b>RECOVERABLE REPLACEMENT</b><p>The updater verifies backups before changing files and retains a journal until completion. Interrupted replacements recover before the UI opens. If the app cannot start, run ScrapLab.Updater.exe; keep its recovery folder until it succeeds.</p></div>
          <div class=""help-item""><b>INSTALLED VERSION</b><p>This copy is <strong id=""helpAppVersion"">loading...</strong>. Use <strong>Check Updates</strong> below whenever you want an immediate check.</p></div>
        </div>
      </div>

      <div class=""help-section"">
        <div class=""help-section-title"">COMMON PROBLEMS</div>
        <div class=""help-grid"">
          <div class=""help-item""><b>THE GAME LOOKS CLOSED BUT CONTROLS STAY LOCKED</b><p>Wait a moment for automatic detection. If needed, open Task Manager and confirm ScrapMechanic.exe and ScrapMechanicServer.exe have exited.</p></div>
          <div class=""help-item""><b>MY SAVE IS NOT LISTED</b><p>Confirm it is a Chapter 2 Survival save, then use Browse. Steam Cloud or another Windows account may store the world under a different User_* folder.</p></div>
          <div class=""help-item""><b>ANTIVIRUS WARNING</b><p>Small unsigned portable utilities can trigger reputation or machine-learning warnings. Download only from the official GitHub release and compare its published SHA-256 checksum.</p></div>
          <div class=""help-item""><b>NEED TO RESTORE</b><p>Close the game, keep the broken file somewhere safe, and copy the timestamped ScrapLab backup back to the original filename and Survival folder.</p></div>
        </div>
      </div>
    </div>
    <div class=""help-foot"">
      <div class=""help-status"" id=""helpStatus"">Tutorial controls are available here whenever you need them.</div>
      <div class=""help-buttons""><button type=""button"" class=""btn"" id=""helpUpdateButton"" onclick=""checkForUpdates(true)"">CHECK UPDATES</button><button type=""button"" class=""btn"" onclick=""resetTutorialPrompt()"">RESET FIRST-RUN PROMPT</button><button type=""button"" class=""btn btn-primary"" onclick=""replayTutorial()"">REPLAY TUTORIAL</button></div>
    </div>
  </div>
</div>

<div class=""tutorial"" id=""tutorial"" role=""dialog"" aria-modal=""true"" aria-labelledby=""tutorialTitle"">
  <div class=""tutorial-shade"" id=""tutorialShadeTop""></div>
  <div class=""tutorial-shade"" id=""tutorialShadeRight""></div>
  <div class=""tutorial-shade"" id=""tutorialShadeBottom""></div>
  <div class=""tutorial-shade"" id=""tutorialShadeLeft""></div>
  <div class=""tutorial-focus"" id=""tutorialFocus""></div>
  <div class=""tutorial-card"" id=""tutorialCard"">
    <div class=""tutorial-rail""></div>
    <div class=""tutorial-content"">
      <div class=""tutorial-meta"">
        <div class=""tutorial-number"">
          <svg viewBox=""0 0 64 64"" aria-hidden=""true"" focusable=""false"">
            <defs>
              <linearGradient id=""tutorialBadgeFaceGradient"" x1=""0%"" y1=""0%"" x2=""0%"" y2=""100%"">
                <stop offset=""0%"" stop-color=""#fff2a0""></stop>
                <stop offset=""42%"" stop-color=""#ffd046""></stop>
                <stop offset=""100%"" stop-color=""#e39a10""></stop>
              </linearGradient>
            </defs>
            <polygon class=""tutorial-number-shadow"" points=""32,2 62,32 32,62 2,32""></polygon>
            <polygon class=""tutorial-number-mount"" points=""32,3 61,32 32,61 3,32""></polygon>
            <polygon class=""tutorial-number-rim"" points=""32,6 58,32 32,58 6,32""></polygon>
            <polygon class=""tutorial-number-face"" points=""32,10 54,32 32,54 10,32""></polygon>
            <polygon class=""tutorial-number-inset"" points=""32,13 51,32 32,51 13,32""></polygon>
            <path class=""tutorial-number-highlight"" d=""M12 30 L32 10 L52 30""></path>
            <path class=""tutorial-number-shade"" d=""M52 34 L32 54 L12 34""></path>
            <text class=""tutorial-number-text"" id=""tutorialNumber"" x=""32"" y=""38"">01</text>
          </svg>
        </div>
        <div><div class=""tutorial-label"" id=""tutorialLabel"">GUIDED WORLD TOUR</div><div class=""tutorial-title"" id=""tutorialTitle"">WELCOME TO SCRAP LAB</div></div>
      </div>
      <p class=""tutorial-text"" id=""tutorialText""></p>
      <div class=""tutorial-tip"" id=""tutorialTip""></div>
    </div>
    <div class=""tutorial-progress"" id=""tutorialProgress""></div>
    <div class=""tutorial-actions"">
      <div class=""tutorial-actions-left""><button type=""button"" class=""btn"" onclick=""skipTutorial()"">EXIT TOUR</button><button type=""button"" class=""btn"" id=""tutorialBack"" onclick=""previousTutorialStep()"">BACK</button></div>
      <button type=""button"" class=""btn btn-primary tutorial-next"" id=""tutorialNext"" onclick=""nextTutorialStep()"">NEXT</button>
    </div>
  </div>
</div>

<div class=""update-modal"" id=""updateModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""updateTitle"" onclick=""updateBackdropClick(event)"">
  <div class=""update-dialog"">
    <div class=""update-hazard""></div>
    <div class=""update-head"">
      <div class=""update-emblem"">
        <svg viewBox=""0 0 64 64"" aria-hidden=""true"" focusable=""false"">
          <polygon class=""update-emblem-shadow"" points=""32,2 62,32 32,62 2,32""></polygon>
          <polygon class=""update-emblem-rim"" points=""32,4 60,32 32,60 4,32""></polygon>
          <polygon class=""update-emblem-face"" points=""32,9 55,32 32,55 9,32""></polygon>
          <path class=""update-emblem-arrow"" d=""M22 31 L32 41 L42 31 M32 40 L32 19""></path>
        </svg>
      </div>
      <div class=""update-heading""><strong id=""updateTitle"">NEW SCRAP LAB BUILD AVAILABLE</strong><span>OFFICIAL GITHUB RELEASE &middot; VERIFIED SELF-UPDATE</span></div>
    </div>
    <div class=""update-body"">
      <p class=""update-intro"" id=""updateIntro"">A newer toolkit build is ready. ScrapLab can install it and reopen automatically.</p>
      <div class=""update-version-rail"">
        <div class=""update-version-node""><b>INSTALLED UNIT</b><strong id=""updateCurrentVersion"">0.0.0</strong></div>
        <div class=""update-flow""></div>
        <div class=""update-version-node latest""><b>AVAILABLE UNIT</b><strong id=""updateLatestVersion"">0.0.0</strong></div>
      </div>
      <div class=""update-proof"">
        <div><b>OFFICIAL SOURCE</b>Only Cooperkit ScrapLab release assets are accepted.</div>
        <div><b>SHA-256 LOCK</b>The download must match GitHub's published digest.</div>
        <div><b>SAFE RELAUNCH</b>One previous EXE is kept for automatic rollback.</div>
      </div>
      <div class=""update-status"" id=""updateStatus"">Ready to download and verify the new toolkit build.</div>
      <div class=""update-progress""><span id=""updateProgressFill""></span></div>
    </div>
    <div class=""update-foot"">
      <div class=""update-foot-note"">Updating ScrapLab does not open, modify, or reinstall any Scrap Mechanic save or game patch.</div>
      <div class=""update-buttons"">
        <button type=""button"" class=""btn"" id=""updateLaterButton"" onclick=""closeUpdateModal()"">LATER</button>
        <button type=""button"" class=""btn"" id=""updateReleaseButton"" onclick=""openUpdateRelease()"">VIEW RELEASE</button>
        <button type=""button"" class=""btn update-install"" id=""updateInstallButton"" onclick=""installAppUpdate()"">UPDATE + RESTART</button>
      </div>
    </div>
  </div>
</div>

<div class=""hotfix-modal gameplay-batch-modal"" id=""gameplayBatchInstallModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""gameplayBatchInstallTitle"" onclick=""gameplayBatchInstallBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""gameplayBatchInstallTitle"">ARM THE COMPLETE GAMEPLAY SET?</strong><span>ONE ELEVATED COORDINATOR &middot; GUARDED PER-MOD TRANSACTIONS</span></div></div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">Install or update every compatible gameplay mod, including 15 save-sensitive wing parts and Better Crafting. Back up your worlds first.</p>
      <div class=""gameplay-batch-stats""><div class=""gameplay-batch-stat""><b>INSTALL</b><strong id=""gameplayBatchInstallCount"">0</strong></div><div class=""gameplay-batch-stat""><b>UPDATE</b><strong id=""gameplayBatchUpdateCount"">0</strong></div><div class=""gameplay-batch-stat""><b>ALREADY ACTIVE</b><strong id=""gameplayBatchActiveCount"">0</strong></div><div class=""gameplay-batch-stat""><b>SKIP</b><strong id=""gameplayBatchSkipCount"">0</strong></div></div>
      <div class=""gameplay-batch-list"" id=""gameplayBatchPreviewList""></div>
      <div class=""gameplay-batch-manual"">DEVELOPER COMMANDS + STACK SIZE MODIFIER: MANUAL &mdash; this batch never installs, updates, removes, or changes either mod.</div>
      <div class=""hotfix-stop"">SCRAP MECHANIC MUST BE COMPLETELY CLOSED UNTIL EVERY STARTED PATCH IS VERIFIED.</div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Confirmation arms the Patch Bay, then Windows requests administrator permission once.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""gameplayBatchInstallCancel"" onclick=""closeGameplayBatchInstall()"">CANCEL</button><button type=""button"" class=""btn update-install"" id=""gameplayBatchInstallConfirm"" onclick=""confirmEnableAllGameplayMods()"">ENABLE ALL COMPATIBLE MODS</button></div></div>
  </div>
</div>

<div class=""hotfix-modal gameplay-batch-modal gameplay-batch-danger"" id=""gameplayBatchDangerModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""gameplayBatchDangerTitle"" onclick=""gameplayBatchDangerBackdropClick(event)"">
  <div class=""hotfix-dialog""><div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""gameplayBatchDangerTitle"">REMOVE ALL GAMEPLAY MODS?</strong><span>SAVE-SENSITIVE PART CHECK &middot; DEPENDENCY-SAFE ORDER</span></div></div>
    <div class=""hotfix-body""><p class=""hotfix-intro"">ScrapLab will remove managed gameplay mods in a guarded order and stop immediately if any removal fails. Developer Commands and Stack Size Modifier remain unchanged.</p>
      <ul class=""gameplay-batch-risk"" id=""gameplayBatchRiskList""></ul>
      <div class=""cannon-danger-ack"" id=""gameplayBatchDangerAckWrap""><label><input type=""checkbox"" id=""gameplayBatchDangerAck"" onchange=""updateGameplayBatchDangerConfirm()""/><span class=""cannon-danger-box""></span><span>I removed the listed custom parts from worlds, inventories, containers, lifts, and saved creations.</span></label></div>
      <div class=""hotfix-stop"">REMOVAL DOES NOT TURN OFF THE PATCH BAY OR TOUCH EITHER MANUAL MOD.</div>
    </div>
    <div class=""hotfix-foot""><div class=""hotfix-foot-note"">Cancel to leave every mod exactly as it is.</div><div class=""hotfix-buttons""><button type=""button"" class=""btn"" id=""gameplayBatchDangerCancel"" onclick=""closeGameplayBatchDanger()"">CANCEL</button><button type=""button"" class=""btn hotfix-confirm"" id=""gameplayBatchDangerConfirm"" onclick=""confirmDisableAllGameplayMods()"" disabled><span>!</span>REMOVE GAMEPLAY MODS</button></div></div>
  </div>
</div>

<div class=""hotfix-modal gameplay-batch-modal gameplay-batch-result"" id=""gameplayBatchResultModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""gameplayBatchResultTitle"" onclick=""gameplayBatchResultBackdropClick(event)"">
  <div class=""hotfix-dialog""><div class=""hotfix-hazard""></div>
    <div class=""hotfix-head""><div class=""hotfix-alert""><span>!</span></div><div class=""hotfix-title""><strong id=""gameplayBatchResultTitle"">GAMEPLAY BATCH COMPLETE</strong><span id=""gameplayBatchResultSubtitle"">VERIFIED PATCH REPORT</span></div></div>
    <div class=""hotfix-body""><div class=""gameplay-batch-stats"" id=""gameplayBatchResultStats""></div><div class=""gameplay-batch-list"" id=""gameplayBatchResultList""></div><div class=""gameplay-batch-manual"">DEVELOPER COMMANDS + STACK SIZE MODIFIER: MANUAL &mdash; their installed states and saved options were preserved.</div></div>
    <div class=""hotfix-foot""><button type=""button"" class=""btn update-install"" id=""gameplayBatchResultClose"" onclick=""closeGameplayBatchResult()"">CLOSE REPORT</button></div>
  </div>
</div>

<div class=""hotfix-modal"" id=""hotfixModal"" role=""dialog"" aria-modal=""true"" aria-labelledby=""hotfixTitle"" onclick=""hotfixBackdropClick(event)"">
  <div class=""hotfix-dialog"">
    <div class=""hotfix-hazard""></div>
    <div class=""hotfix-head"">
      <div class=""hotfix-alert""><span>!</span></div>
      <div class=""hotfix-title""><strong id=""hotfixTitle"">SYSTEM MODIFICATION WARNING</strong><span>CUMULATIVE SCRAP MECHANIC 1.0.2 HOTFIX</span></div>
    </div>
    <div class=""hotfix-body"">
      <p class=""hotfix-intro"">ScrapLab is ready to install or update the temporary game hotfix.</p>
      <ul class=""hotfix-checks"">
        <li>Only supported original files or verified ScrapLab versions are accepted.</li>
        <li>Previously installed raid fixes are preserved when new fixes are added.</li>
        <li>A checksum-verified backup is created before any script is changed.</li>
        <li>The cumulative hotfix repairs stuck raids and fertilizer growth timing.</li>
        <li>The generated script cache is reset so changes load without <strong>-dev</strong>.</li>
      </ul>
      <div class=""hotfix-stop"">SCRAP MECHANIC MUST BE COMPLETELY CLOSED BEFORE INSTALLATION.</div>
    </div>
    <div class=""hotfix-foot"">
      <div class=""hotfix-foot-note"">Windows requests administrator permission once per ScrapLab session; later patch actions reuse that protected session.</div>
      <div class=""hotfix-buttons"">
        <button type=""button"" class=""btn"" onclick=""closeHotfixConfirm()"">CANCEL</button>
        <button type=""button"" class=""btn hotfix-confirm"" id=""hotfixConfirmButton"" onclick=""confirmHotfixInstall()""><span>!</span>INSTALL HOTFIX</button>
      </div>
    </div>
  </div>
</div>

<div class=""busy"" id=""busy""><div class=""busy-card""><div class=""busy-icon""><span>!</span></div>
  <strong id=""busyTitle"">READING WORLD DATABASE</strong><p id=""busyText"">Local operation in progress.</p>
  <div class=""loading-status""><span id=""busyPhase"">INITIALIZING</span><b id=""busyPercent"">0%</b></div>
  <div class=""loading-track""><div class=""loading-fill"" id=""busyProgressFill""></div></div>
</div></div>
<div class=""update-toast"" id=""updateToast""><button type=""button"" aria-label=""Close update message"" onclick=""closeUpdateToast()"">&times;</button><b id=""updateToastTitle"">UPDATE STATUS</b><span id=""updateToastText""></span></div>

<script>
var currentPath='';
var lastAnalysis=null;
var lastBackupPath='';
var saveItems=[];
var scrollDrag=false;
var scrollDragY=0;
var scrollDragTop=0;
var scrollUiQueued=false;
var scrollIdleTimer=0;
var machineryScrollbars=[];
var machineryScrollDrag=null;
var machineryScrollRefreshQueued=false;
var smoothScrollRunning=false;
var smoothScrollTarget=0;
var smoothScrollPane=null;
var gameRunning=null;
var operationBusy=false;
var performanceOperationId='';
var performancePollTimer=0;
var performanceStatus=null;
var performanceResult=null;
var performancePath='';
var performanceActive=false;
var performanceWorldFilter='all';
var performanceExplorerOpen=false;
var performanceExplorerPage=null;
var performanceExplorerWorldId=null;
var performanceExplorerOffset=0;
var performanceExplorerLimit=25;
var performanceExportMessage='';
var performanceExportFailed=false;
var creationOperationId='';
var creationPollTimer=0;
var creationStatus=null;
var creationSummary=null;
var creationPath='';
var creationActive=false;
var creationPage=null;
var creationPageOffset=0;
var creationPageLimit=64;
var creationRowHeight=86;
var creationFilterTimer=0;
var creationFetchTimer=0;
var creationFiltersOpen=false;
var creationSelected={};
var creationSelectedCount=0;
var creationDetail=null;
var creationDetailKey='';
var creationInspectorTab='overview';
var creationContainsUuid='';
var creationCleanupPreview=null;
var creationCleanupOperationId='';
var creationCleanupPollTimer=0;
var creationReopenAfterScan=false;
var busyProgressValue=0;
var busyProgressTimer=0;
var busyHideTimer=0;
var busyProgressToken=0;
var tutorialActive=false;
var tutorialIndex=0;
var tutorialStartScroll=0;
var tutorialResultHtml='';
var tutorialOfferChecks=0;
var secretModsEnabled=false;
var secretModCategory='all';
var secretResourceLocatorInstalled=false;
var secretResourceLocatorNeedsUpdate=false;
var secretResourceLocatorCompatibility='';
var secretResourceLocatorCanApply=true;
var secretResourceLocatorReason='';
var secretRevivalBuffInstalled=false;
var secretRevivalBuffNeedsUpdate=false;
var secretRevivalBuffCompatibility='';
var secretRevivalBuffCanApply=true;
var secretRevivalBuffReason='';
var secretFullSpeedCarryingInstalled=false;
var secretFullSpeedCarryingNeedsUpdate=false;
var secretFullSpeedCarryingCompatibility='';
var secretFullSpeedCarryingCanApply=true;
var secretFullSpeedCarryingReason='';
var secretBetterEnginesInstalled=false;
var secretBetterEnginesNeedsUpdate=false;
var secretBetterEnginesCompatibility='';
var secretBetterEnginesCanApply=true;
var secretBetterEnginesReason='';
var secretBetterFreezerBeehiveInstalled=false;
var secretBetterFreezerBeehiveNeedsUpdate=false;
var secretBetterFreezerBeehiveCompatibility='';
var secretBetterFreezerBeehiveCanApply=true;
var secretBetterFreezerBeehiveReason='';
var secretBetterPlasmaDrillsInstalled=false;
var secretBetterPlasmaDrillsNeedsUpdate=false;
var secretBetterPlasmaDrillsCompatibility='';
var secretBetterPlasmaDrillsCanApply=true;
var secretBetterPlasmaDrillsReason='';
var secretRaidDetectorInstalled=false;
var secretRaidDetectorNeedsUpdate=false;
var secretRaidDetectorCompatibility='';
var secretRaidDetectorCanApply=true;
var secretRaidDetectorReason='';
var secretWirelessVacuumPipeInstalled=false;
var secretWirelessVacuumPipeNeedsUpdate=false;
var secretWirelessVacuumPipeCompatibility='';
var secretWirelessVacuumPipeCanApply=true;
var secretWirelessVacuumPipeReason='';
var secretNetworkStorageChestInstalled=false;
var secretNetworkStorageChestNeedsUpdate=false;
var secretNetworkStorageChestCompatibility='';
var secretNetworkStorageChestCanApply=true;
var secretNetworkStorageChestReason='';
var secretTreeSaplingsInstalled=false;
var secretTreeSaplingsNeedsUpdate=false;
var secretTreeSaplingsCompatibility='';
var secretTreeSaplingsCanApply=true;
var secretTreeSaplingsReason='';
function catalogMod(key,name,id){
 return {key:key,name:name,id:id,installed:false,update:false,can:true,reason:'',compatibility:'',paused:false};
}
var portableMod=catalogMod('portable-production','Portable Production','portableProduction');
var secretPortableProductionDangerAction='';
var wingMod=catalogMod('aerodynamic-wings','Aerodynamic Wings','aerodynamicWings');
var craftingMod=catalogMod('better-crafting','Better Crafting','betterCrafting');
var secretAerodynamicWingsDangerAction='';
var secretDeveloperCommandsInstalled=false;
var secretDeveloperCommandsNeedsUpdate=false;
var secretDeveloperCommandsError='';
var secretDeveloperCommandsCompatibility='';
var secretDeveloperCommandsCanApply=true;
var secretDeveloperCommandsReason='';
var secretDeveloperCommandsMode='host';
var commandUpgradePending=false;
var developerCommandDraftMode='host';
var stackSizeModifierLoaded=false;
var stackSizeModifierWarning='';
var secretStackSizeModifierInstalled=false;
var secretStackSizeModifierNeedsUpdate=false;
var secretStackSizeModifierCompatibility='';
var secretStackSizeModifierCanApply=true;
var secretStackSizeModifierReason='';
var secretStackSizeModifierInstalledMode='';
var stackSizeDangerAction='';
var stackSizeModifierCloseApp=false;
var stackSizeInputSnapshot=null;
var stackSizeModifierSaved={globalPreset:1,blocks:1,interactives:1,parts:1,consumables:1};
var stackSizeModifierDraft={globalPreset:1,blocks:1,interactives:1,parts:1,consumables:1};
var secretChemicalFertilizerInstalled=false;
var secretChemicalFertilizerNeedsUpdate=false;
var secretChemicalFertilizerCompatibility='';
var secretChemicalFertilizerCanApply=true;
var secretChemicalFertilizerReason='';
var secretDualFluidCannonInstalled=false;
var secretDualFluidCannonNeedsUpdate=false;
var secretDualFluidCannonError='';
var secretDualFluidCannonCompatibility='';
var secretDualFluidCannonCanApply=true;
var secretDualFluidCannonReason='';
var secretModBusy=false;
var secretModBusyTarget='';
var secretGameplayBatchBusy=false;
var secretGameplayBatchAutoArmed=false;
var gamePatchRequestCounter=0;
var pendingGamePatchOperation=null;
var secretWirelessVacuumPipeDangerAction='';
var secretRaidDetectorDangerAction='';
var secretNetworkStorageChestDangerAction='';
var secretTreeSaplingsDangerAction='';
var secretPlasmaDangerAction='';
var secretDependencyAction='';
var secretCannonDangerAction='';
var appVersion='';
var updateCheckBusy=false;
var updateCheckManual=false;
var updateInstallBusy=false;
var updateProgressValue=0;
var updateProgressTimer=0;
var updateState=null;
var pendingUpdateState=null;
var updateDismissedTag='';
var updateToastTimer=0;
var pendingDroppedEntityId=0;
var pendingDroppedItem=null;
var pendingDroppedMode='';
var itemSummaryScrollDrag=false;
var itemSummaryScrollDragY=0;
var itemSummaryScrollDragTop=0;
var droppedItemsCollapsed=false;
var tutorialSteps=[
 {target:'identityPanel',badge:'00',label:'GUIDED WORLD TOUR',title:'WELCOME TO SCRAP LAB',
  text:'ScrapLab inspects worlds, finds performance hotspots and loose items, and offers backup-first recovery tools.',
  tip:'This tour only points things out. It changes nothing.'},
 {target:'selectorPanel',badge:'01',label:'STEP 1 — SAFETY FIRST',title:'CLOSE SCRAP MECHANIC',
  text:'Close Scrap Mechanic before opening a save. ScrapLab locks world controls while the game is running.',
  tip:'The controls unlock automatically when the game closes.'},
 {target:'savePicker',badge:'02',label:'STEP 2 — WORLD SELECTION',title:'CHOOSE THE CORRECT SAVE',
  text:'Choose your world from the list and check its name and date. Use Browse only if it is missing.',
  tip:'Pick the normal .db file, not a .scraplab-backup or legacy .raidrescue-backup file.'},
 {target:'analyzeBtn',badge:'03',label:'STEP 3 — READ-ONLY CHECK',title:'ANALYZE BEFORE REPAIRING',
  text:'Analyze World checks database health and stored raids without editing anything.',
  tip:'Loose items are scanned separately only when you request it.'},
 {target:'tutorialRaidExample',fallback:'result',badge:'04',label:'STEP 4 — UNDERSTAND THE REPORT',title:'READ EACH RAID CARD',
  text:'Each card shows the raid tier, threat, robots, crops, and timing. Read any warning before repairing.',
  tip:'A high raid tier by itself does not mean the raid is bugged.'},
 {target:'droppedItemsZone',fallback:'result',badge:'05',label:'STEP 5 — LOOSE ITEM RECOVERY',title:'REVIEW DROPPED WORLD ITEMS',
  text:'Click Scan Loose Items to load pickup icons, totals, positions, and despawn timers.',
  tip:'Both actions create and verify a backup before changing the save.'},
 {target:'clearAllBtn',fallback:'diagnosticsPanel',badge:'06',label:'STEP 6 — SAVE REPAIR',title:'RESOLVE RAIDS SAFELY',
  text:'Resolve & Clear Raids backs up the save, releases its registered crops, then removes the stored raid state.',
  tip:'Active crop growth is preserved while builds, inventory, quests, and players stay untouched.'},
 {target:'repairActionsBar',fallback:'diagnosticsPanel',badge:'07',label:'STEP 7 — BACKUP-FIRST REPAIR',title:'KEEP THE VERIFIED BACKUP',
  text:'Every save repair creates and checks a timestamped backup before the database changes.',
  tip:'Test the repaired world before deleting its backup.'},
 {target:'helpBtn',badge:'08',label:'STEP 8 — HELP IS ALWAYS HERE',title:'OPEN THE FIELD MANUAL',
  text:'Use the ? button anytime for instructions, troubleshooting, and backup help.',
  tip:'You can also replay this tour from the Help menu.'},
 {target:'identityPanel',badge:'OK',label:'TOUR COMPLETE',title:'YOU ARE READY',
  text:'Close the game, choose the world, analyze, review, then repair. Test the world before deleting its backup.',
  tip:'Unsure about anything? Stop and open Help.'}
];

function beginWindowDrag(){window.external.BeginDrag();}
function minimizeWindow(){window.external.Minimize();}
function closeWindow(){
 if(updateInstallBusy||pendingGamePatchOperation||(operationBusy&&creationCleanupOperationId))return;
 if(isStackSizeModifierOpen()){requestCloseStackSizeModifierOptions(true);return;}
 window.external.CloseWindow();
}
function beginGamePatchOperation(action,enabled,mode,completed,errorMessage){
 if(pendingGamePatchOperation)return false;
 gamePatchRequestCounter++;
 var requestId=String(gamePatchRequestCounter);
 pendingGamePatchOperation={id:requestId,completed:completed,error:errorMessage||'The patch helper did not return a result.'};
 var started=false;
 try{started=!!window.external.BeginGamePatchOperation(action,!!enabled,mode||'',requestId);}catch(e){}
 if(!started){
  var pending=pendingGamePatchOperation;pendingGamePatchOperation=null;
  window.setTimeout(function(){pending.completed({Success:false,Error:pending.error});},0);
  return false;
 }
 return true;
}
function receiveGamePatchOperation(text,requestId){
 var pending=pendingGamePatchOperation;
 if(!pending||String(requestId)!==pending.id)return;
 pendingGamePatchOperation=null;
 var data;
 try{data=parseResult(text);}catch(e){data={Success:false,Error:e.message||pending.error};}
 window.setTimeout(function(){pending.completed(data);},0);
}
function loadAppUpdateState(){
 try{appVersion=String(window.external.GetAppVersion()||'');}catch(e){appVersion='';}
 var versionNode=document.getElementById('helpAppVersion');
 if(versionNode)versionNode.innerText=appVersion?'version '+appVersion:'an unknown version';
 try{
  var startup=parseResult(window.external.ConsumeUpdateStartupStatus());
  if(startup.HasStatus){
   if(startup.Success)showUpdateToast('SCRAP LAB UPDATED','ScrapLab '+escPlain(startup.Version)+' installed and reopened successfully.','good',7000);
   else showUpdateToast('UPDATE RECOVERY',startup.Error||'The previous ScrapLab bundle was restored.','bad',9000);
  }
 }catch(e){}
}
function clearMapCache(){
 var status=document.getElementById('mapMaintenanceStatus');
 try{var data=parseResult(window.external.ClearWorldMapCache());status.innerText=data.Success?'Map cache cleared. Reopen the map to rebuild it.':data.Error;}
 catch(e){status.innerText='Map cache could not be cleared. Close map windows and try again.';}
}
function exportMapDiagnostics(){
 var status=document.getElementById('mapMaintenanceStatus');
 try{var data=parseResult(window.external.ExportWorldMapDiagnostics());status.innerText=data.Success?'Diagnostics saved locally.':data.Cancelled?'Export cancelled.':data.Error;}
 catch(e){status.innerText='Diagnostics could not be saved.';}
}
function escPlain(value){return value===null||typeof value==='undefined'?'':String(value);}
function updateUiBlocked(){
 if(operationBusy||tutorialActive||updateInstallBusy)return true;
 var ids=['updateModal','onboardModal','helpModal','hotfixModal','itemClearModal','itemSummaryModal','dependencyModal','developerCommandModal','portableProductionDangerModal','aerodynamicWingsDangerModal','treeSaplingsDangerModal','networkStorageChestDangerModal','wirelessVacuumPipeDangerModal','raidDetectorDangerModal','plasmaDangerModal','cannonDangerModal','gameplayBatchInstallModal','gameplayBatchDangerModal','gameplayBatchResultModal','creationCleanupModal','creationLayer','secretModsLayer'];
 for(var i=0;i<ids.length;i++){
  var node=document.getElementById(ids[i]);
  if(node&&String(node.className).indexOf('show')>=0)return true;
 }
 return false;
}
function checkForUpdates(manual){
 manual=!!manual;
 if(updateCheckBusy){
  if(manual)setHelpUpdateStatus('UPDATE CHECK ALREADY RUNNING.','');
  return;
 }
 updateCheckBusy=true;updateCheckManual=manual;
 var button=document.getElementById('helpUpdateButton');
 if(button)button.disabled=true;
 if(manual)setHelpUpdateStatus('CONTACTING THE OFFICIAL GITHUB RELEASE...','');
 var started=false;
 try{started=!!window.external.CheckForUpdates(manual);}catch(e){}
 if(!started){
  updateCheckBusy=false;
  if(button)button.disabled=false;
  if(manual)setHelpUpdateStatus('THE UPDATE SERVICE IS BUSY. TRY AGAIN IN A MOMENT.','bad');
 }
}
function receiveUpdateCheck(text,manual){
 updateCheckBusy=false;
 var button=document.getElementById('helpUpdateButton');
 if(button)button.disabled=false;
 var data=parseResult(text),wasManual=!!manual||updateCheckManual;
 updateCheckManual=false;
 if(!data.Success){
  if(wasManual){
   setHelpUpdateStatus(data.Error||'Could not check GitHub right now.','bad');
   showUpdateToast('UPDATE CHECK FAILED',data.Error||'Could not check GitHub right now.','bad',7000);
  }
  return;
 }
 if(!data.UpdateAvailable){
  if(wasManual){
   setHelpUpdateStatus('SCRAP LAB '+escPlain(data.CurrentVersion)+' IS UP TO DATE.','good');
   showUpdateToast('SCRAP LAB CURRENT','You already have the latest ScrapLab release.','good',4500);
  }
  return;
 }
 updateState=data;
 if(wasManual){
  closeHelp();
  showUpdateModal(data);
 }else if(updateDismissedTag!==String(data.TagName||'')&&!updateUiBlocked()){
  showUpdateModal(data);
 }else{
  pendingUpdateState=data;
 }
}
function setHelpUpdateStatus(message,kind){
 var status=document.getElementById('helpStatus');
 if(!status)return;
 status.className='help-status'+(kind?' '+kind:'');
 status.innerText=message;
}
function showUpdateModal(data){
 if(!data||updateInstallBusy)return;
 pendingUpdateState=null;updateState=data;
 closeSaveMenu();closeHotfixConfirm();closeSecretMods();
 document.getElementById('updateCurrentVersion').innerText=data.CurrentVersion||appVersion||'UNKNOWN';
 document.getElementById('updateLatestVersion').innerText=data.LatestVersion||data.TagName||'NEW';
 var status=document.getElementById('updateStatus');
 status.className=data.CanAutoUpdate?'update-status':'update-status bad';
 status.innerText=data.CanAutoUpdate
  ?'Ready to download, verify, install, and reopen ScrapLab.'
  :(data.Error||'Automatic installation is unavailable for this release.');
 var install=document.getElementById('updateInstallButton');
 install.disabled=!data.CanAutoUpdate;
 install.innerText=data.CanAutoUpdate?'UPDATE + RESTART':'AUTO-UPDATE UNAVAILABLE';
 document.getElementById('updateLaterButton').disabled=false;
 document.getElementById('updateReleaseButton').disabled=false;
 document.getElementById('updateModal').className='update-modal show';
 window.setTimeout(function(){(data.CanAutoUpdate?install:document.getElementById('updateReleaseButton')).focus();},35);
}
function maybeShowPendingUpdate(){
 if(!pendingUpdateState||updateUiBlocked())return;
 if(updateDismissedTag===String(pendingUpdateState.TagName||'')){pendingUpdateState=null;return;}
 showUpdateModal(pendingUpdateState);
}
function updateBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('updateModal'))closeUpdateModal();
}
function closeUpdateModal(){
 if(updateInstallBusy)return;
 if(updateState)updateDismissedTag=String(updateState.TagName||'');
 document.getElementById('updateModal').className='update-modal';
}
function openUpdateRelease(){
 if(!updateState||!updateState.ReleaseUrl)return;
 try{window.external.OpenUpdateRelease(String(updateState.ReleaseUrl));}catch(e){}
}
function setUpdateProgress(value){
 updateProgressValue=Math.max(0,Math.min(100,Number(value)||0));
 var fill=document.getElementById('updateProgressFill');
 if(fill)fill.style.width=Math.round(updateProgressValue)+'%';
}
function startUpdateProgress(){
 if(updateProgressTimer)window.clearInterval(updateProgressTimer);
 setUpdateProgress(4);
 updateProgressTimer=window.setInterval(function(){
  var ceiling=92;
  if(updateProgressValue>=ceiling)return;
  var step=updateProgressValue<28?3.4:(updateProgressValue<65?1.7:.55);
  setUpdateProgress(Math.min(ceiling,updateProgressValue+step));
 },110);
}
function finishUpdateProgress(success){
 if(updateProgressTimer){window.clearInterval(updateProgressTimer);updateProgressTimer=0;}
 setUpdateProgress(success?100:0);
}
function installAppUpdate(){
 if(updateInstallBusy||!updateState||!updateState.CanAutoUpdate)return;
 updateInstallBusy=true;
 var modal=document.getElementById('updateModal');
 modal.className='update-modal show installing';
 document.getElementById('updateLaterButton').disabled=true;
 document.getElementById('updateReleaseButton').disabled=true;
 var button=document.getElementById('updateInstallButton');
 button.disabled=true;button.innerText='VERIFYING UPDATE...';
 var status=document.getElementById('updateStatus');
 status.className='update-status';
 status.innerText='Downloading and verifying the complete app, map interface, and dependencies. ScrapLab will restart after the bundle is ready.';
 startUpdateProgress();
 var started=false;
 try{
  started=!!window.external.InstallAppUpdate(
   String(updateState.LatestVersion));
 }catch(e){}
 if(!started)receiveUpdateInstall(JSON.stringify({Success:false,Error:'The update service is already busy.'}),false);
}
function receiveUpdateInstall(text){
 var data=parseResult(text);
 var modal=document.getElementById('updateModal'),status=document.getElementById('updateStatus');
 if(data.Success&&data.ReadyToRestart){
  finishUpdateProgress(true);
  status.className='update-status good';
  status.innerText='UPDATE VERIFIED. Closing ScrapLab and reopening the new version...';
  document.getElementById('updateInstallButton').innerText='RESTARTING...';
  window.setTimeout(function(){window.external.CloseWindow();},850);
  return;
 }
 finishUpdateProgress(false);
 updateInstallBusy=false;
 modal.className='update-modal show';
 status.className='update-status bad';
 status.innerText=data.Error||'The update could not be installed. This copy was not changed.';
 document.getElementById('updateLaterButton').disabled=false;
 document.getElementById('updateReleaseButton').disabled=false;
 var button=document.getElementById('updateInstallButton');
 button.disabled=!updateState||!updateState.CanAutoUpdate;
 button.innerText='TRY UPDATE AGAIN';
}
function showUpdateToast(title,message,kind,duration){
 var toast=document.getElementById('updateToast');
 if(!toast)return;
 if(updateToastTimer)window.clearTimeout(updateToastTimer);
 document.getElementById('updateToastTitle').innerText=title||'UPDATE STATUS';
 document.getElementById('updateToastText').innerText=message||'';
 toast.className='update-toast show'+(kind?' '+kind:'');
 updateToastTimer=window.setTimeout(closeUpdateToast,duration||5500);
}
function closeUpdateToast(){
 if(updateToastTimer)window.clearTimeout(updateToastTimer);
 updateToastTimer=0;
 var toast=document.getElementById('updateToast');
 if(toast)toast.className='update-toast';
}
function secretTriggerMouseDown(e){
 e=e||window.event;
 e.cancelBubble=true;
 if(e.preventDefault)e.preventDefault();
 e.returnValue=false;
 return false;
}
function captureSecretCompatibility(kind,data){
 var state=String(data.CompatibilityState||'');
 var canApply=data.CanApply!==false;
 var reason=String(data.CompatibilityReason||'');
 if(kind==='resource'){
 secretResourceLocatorCompatibility=state;
 secretResourceLocatorCanApply=canApply;
 secretResourceLocatorReason=reason;
 }else if(kind==='revival'){
  secretRevivalBuffCompatibility=state;
  secretRevivalBuffCanApply=canApply;
  secretRevivalBuffReason=reason;
 }else if(kind==='carrying'){
  secretFullSpeedCarryingCompatibility=state;
  secretFullSpeedCarryingCanApply=canApply;
  secretFullSpeedCarryingReason=reason;
  }else if(kind==='engines'){
   secretBetterEnginesCompatibility=state;
   secretBetterEnginesCanApply=canApply;
   secretBetterEnginesReason=reason;
  }else if(kind==='freezerBeehive'){
   secretBetterFreezerBeehiveCompatibility=state;
   secretBetterFreezerBeehiveCanApply=canApply;
   secretBetterFreezerBeehiveReason=reason;
  }else if(kind==='plasma'){
   secretBetterPlasmaDrillsCompatibility=state;
   secretBetterPlasmaDrillsCanApply=canApply;
   secretBetterPlasmaDrillsReason=reason;
  }else if(kind==='detector'){
   secretRaidDetectorCompatibility=state;
   secretRaidDetectorCanApply=canApply;
   secretRaidDetectorReason=reason;
  }else if(kind==='wirelessPipe'){
   secretWirelessVacuumPipeCompatibility=state;
   secretWirelessVacuumPipeCanApply=canApply;
   secretWirelessVacuumPipeReason=reason;
  }else if(kind==='networkStorage'){
   secretNetworkStorageChestCompatibility=state;
   secretNetworkStorageChestCanApply=canApply;
   secretNetworkStorageChestReason=reason;
  }else if(kind==='treeSaplings'){
   secretTreeSaplingsCompatibility=state;
   secretTreeSaplingsCanApply=canApply;
   secretTreeSaplingsReason=reason;
 }else if(kind==='commands'){
  secretDeveloperCommandsCompatibility=state;
  secretDeveloperCommandsCanApply=canApply;
  secretDeveloperCommandsReason=reason;
 }else if(kind==='stackSize'){
  secretStackSizeModifierCompatibility=state;
  secretStackSizeModifierCanApply=canApply;
  secretStackSizeModifierReason=reason;
 }else if(kind==='chemical'){
  secretChemicalFertilizerCompatibility=state;
  secretChemicalFertilizerCanApply=canApply;
  secretChemicalFertilizerReason=reason;
 }else if(kind==='cannon'){
  secretDualFluidCannonCompatibility=state;
  secretDualFluidCannonCanApply=canApply;
  secretDualFluidCannonReason=reason;
 }
}
function reapplyRequired(state){
 return String(state||'').indexOf('REINSTALL REQUIRED')===0;
}
function patchUpdateLabel(state){
 if(reapplyRequired(state)||state==='COMPATIBLE GAME UPDATE')return compatibilityStateLabel(false,state);
 return 'UPDATE AVAILABLE';
}
function compatibilityStateLabel(installed,state,fallback){
 if(installed)return 'INSTALLED';
 if(state==='COMPATIBLE GAME UPDATE')return 'GAME UPDATED - RE-ENABLE';
 if(state==='REINSTALL REQUIRED - VERIFIED GAME UPDATE')return 'GAME UPDATED - REAPPLY BEFORE LOADING';
 if(state==='REINSTALL REQUIRED - SAVE PARTS AT RISK'||state==='REINSTALL REQUIRED - SAVE PART AT RISK')return 'REINSTALL REQUIRED - SAVE PART AT RISK';
 if(state==='GAME UPDATE CHANGED REQUIRED CODE')return 'GAME UPDATE CHANGED REQUIRED CODE';
 if(state==='OTHER MODIFICATION DETECTED')return 'OTHER MODIFICATION DETECTED';
 if(state==='PARTIAL PATCH - REPAIR REQUIRED')return 'PARTIAL PATCH \u2014 REPAIR REQUIRED';
 return fallback||'NOT INSTALLED';
}
function renderCompatibilityReason(id,installed,canApply,reason,showUpdate){
 var node=document.getElementById(id);
 if(!node)return;
 var show=!!reason&&((!installed&&!canApply)||!!showUpdate);
 node.className=show?'secret-compat-reason show':'secret-compat-reason';
 node.innerText=show?reason:'';
}
function loadSecretModsState(){
 try{secretModsEnabled=!!window.external.GetSecretModsEnabled();}catch(e){secretModsEnabled=false;}
 var installedSecretMod=false;
 try{
  var data=parseResult(window.external.GetResourceLocatorModStatus());
  if(data.Success){
   secretResourceLocatorInstalled=!!data.Installed;
   secretResourceLocatorNeedsUpdate=!!data.NeedsUpdate;
   captureSecretCompatibility('resource',data);
   installedSecretMod=installedSecretMod||secretResourceLocatorInstalled;
  }else{
   showSecretModFeedback(data.Error||'Could not read the installed resource-locator state.','bad');
  }
 }catch(e){
 showSecretModFeedback('Could not read the installed resource-locator state.','bad');
 }
 try{
  var revivalData=parseResult(window.external.GetRevivalBuffModStatus());
  if(revivalData.Success){
   secretRevivalBuffInstalled=!!revivalData.Installed;
   secretRevivalBuffNeedsUpdate=!!revivalData.NeedsUpdate;
   captureSecretCompatibility('revival',revivalData);
   installedSecretMod=installedSecretMod||secretRevivalBuffInstalled;
  }else{
   showSecretModFeedback(revivalData.Error||'Could not read the installed revival-buff state.','bad');
  }
 }catch(e){
  showSecretModFeedback('Could not read the installed revival-buff state.','bad');
 }
 try{
  var carryingData=parseResult(window.external.GetFullSpeedCarryingModStatus());
  if(carryingData.Success){
   secretFullSpeedCarryingInstalled=!!carryingData.Installed;
   secretFullSpeedCarryingNeedsUpdate=!!carryingData.NeedsUpdate;
   captureSecretCompatibility('carrying',carryingData);
   installedSecretMod=installedSecretMod||secretFullSpeedCarryingInstalled;
  }else{
   secretFullSpeedCarryingCanApply=false;
   secretFullSpeedCarryingReason=carryingData.Error||'Could not read the Full-Speed Carrying state.';
   showSecretModFeedback(secretFullSpeedCarryingReason,'bad');
  }
 }catch(e){
  secretFullSpeedCarryingCanApply=false;
  secretFullSpeedCarryingReason='Could not read the Full-Speed Carrying state.';
  showSecretModFeedback(secretFullSpeedCarryingReason,'bad');
 }
 try{
  var enginesData=parseResult(window.external.GetBetterEnginesModStatus());
  if(enginesData.Success){
   secretBetterEnginesInstalled=!!enginesData.Installed;
   secretBetterEnginesNeedsUpdate=!!enginesData.NeedsUpdate;
   captureSecretCompatibility('engines',enginesData);
   installedSecretMod=installedSecretMod||secretBetterEnginesInstalled;
  }else{
   secretBetterEnginesCanApply=false;
   secretBetterEnginesReason=enginesData.Error||'Could not read the Better Engines state.';
   showSecretModFeedback(secretBetterEnginesReason,'bad');
  }
 }catch(e){
  secretBetterEnginesCanApply=false;
  secretBetterEnginesReason='Could not read the Better Engines state.';
  showSecretModFeedback(secretBetterEnginesReason,'bad');
 }
  try{
   var freezerBeehiveData=parseResult(window.external.GetBetterFreezerBeehiveModStatus());
   if(freezerBeehiveData.Success){
    secretBetterFreezerBeehiveInstalled=!!freezerBeehiveData.Installed;
    secretBetterFreezerBeehiveNeedsUpdate=!!freezerBeehiveData.NeedsUpdate;
    captureSecretCompatibility('freezerBeehive',freezerBeehiveData);
    installedSecretMod=installedSecretMod||secretBetterFreezerBeehiveInstalled;
   }else{
    secretBetterFreezerBeehiveCanApply=false;
    secretBetterFreezerBeehiveReason=freezerBeehiveData.Error||'Could not read the Better Freezer & Beehive state.';
    showSecretModFeedback(secretBetterFreezerBeehiveReason,'bad');
   }
  }catch(e){
   secretBetterFreezerBeehiveCanApply=false;
   secretBetterFreezerBeehiveReason='Could not read the Better Freezer & Beehive state.';
   showSecretModFeedback(secretBetterFreezerBeehiveReason,'bad');
  }
  try{
   var plasmaData=parseResult(window.external.GetBetterPlasmaDrillsModStatus());
  if(plasmaData.Success){
   secretBetterPlasmaDrillsInstalled=!!plasmaData.Installed;
   secretBetterPlasmaDrillsNeedsUpdate=!!plasmaData.NeedsUpdate;
   captureSecretCompatibility('plasma',plasmaData);
   installedSecretMod=installedSecretMod||secretBetterPlasmaDrillsInstalled;
  }else{
   secretBetterPlasmaDrillsCanApply=false;
   secretBetterPlasmaDrillsReason=plasmaData.Error||'Could not read the Better Plasma Drills state.';
   showSecretModFeedback(secretBetterPlasmaDrillsReason,'bad');
  }
  }catch(e){
   secretBetterPlasmaDrillsCanApply=false;
   secretBetterPlasmaDrillsReason='Could not read the Better Plasma Drills state.';
   showSecretModFeedback(secretBetterPlasmaDrillsReason,'bad');
  }
  try{
   var detectorData=parseResult(window.external.GetRaidDetectorModStatus());
    if(detectorData.Success){
     secretRaidDetectorInstalled=!!detectorData.Installed;
     secretRaidDetectorNeedsUpdate=!!detectorData.NeedsUpdate;
     captureSecretCompatibility('detector',detectorData);
    installedSecretMod=installedSecretMod||secretRaidDetectorInstalled;
   }else{
    secretRaidDetectorCanApply=false;
    secretRaidDetectorReason=detectorData.Error||'Could not read the Raid Detector state.';
    showSecretModFeedback(secretRaidDetectorReason,'bad');
   }
  }catch(e){
   secretRaidDetectorCanApply=false;
   secretRaidDetectorReason='Could not read the Raid Detector state.';
   showSecretModFeedback(secretRaidDetectorReason,'bad');
  }
  try{
   var wirelessPipeData=parseResult(window.external.GetWirelessVacuumPipeModStatus());
   if(wirelessPipeData.Success){
    secretWirelessVacuumPipeInstalled=!!wirelessPipeData.Installed;
    secretWirelessVacuumPipeNeedsUpdate=!!wirelessPipeData.NeedsUpdate;
    captureSecretCompatibility('wirelessPipe',wirelessPipeData);
    installedSecretMod=installedSecretMod||secretWirelessVacuumPipeInstalled;
   }else{
    secretWirelessVacuumPipeCanApply=false;
    secretWirelessVacuumPipeReason=wirelessPipeData.Error||'Could not read the Wireless Vacuum Pipe state.';
    showSecretModFeedback(secretWirelessVacuumPipeReason,'bad');
   }
  }catch(e){
   secretWirelessVacuumPipeCanApply=false;
   secretWirelessVacuumPipeReason='Could not read the Wireless Vacuum Pipe state.';
   showSecretModFeedback(secretWirelessVacuumPipeReason,'bad');
  }
  try{
   var networkStorageData=parseResult(window.external.GetNetworkStorageChestModStatus());
   if(networkStorageData.Success){
    secretNetworkStorageChestInstalled=!!networkStorageData.Installed;
    secretNetworkStorageChestNeedsUpdate=!!networkStorageData.NeedsUpdate;
    captureSecretCompatibility('networkStorage',networkStorageData);
    installedSecretMod=installedSecretMod||secretNetworkStorageChestInstalled;
   }else{
    secretNetworkStorageChestCanApply=false;
    secretNetworkStorageChestReason=networkStorageData.Error||'Could not read the Network Storage Chest state.';
    showSecretModFeedback(secretNetworkStorageChestReason,'bad');
   }
  }catch(e){
   secretNetworkStorageChestCanApply=false;
   secretNetworkStorageChestReason='Could not read the Network Storage Chest state.';
   showSecretModFeedback(secretNetworkStorageChestReason,'bad');
  }
  try{
   var treeSaplingsData=parseResult(window.external.GetTreeSaplingsModStatus());
   if(treeSaplingsData.Success){
    secretTreeSaplingsInstalled=!!treeSaplingsData.Installed;
    secretTreeSaplingsNeedsUpdate=!!treeSaplingsData.NeedsUpdate;
    captureSecretCompatibility('treeSaplings',treeSaplingsData);
    installedSecretMod=installedSecretMod||secretTreeSaplingsInstalled;
   }else{
    secretTreeSaplingsCanApply=false;
    secretTreeSaplingsReason=treeSaplingsData.Error||'Could not read the Tree Saplings state.';
    showSecretModFeedback(secretTreeSaplingsReason,'bad');
   }
  }catch(e){
   secretTreeSaplingsCanApply=false;
   secretTreeSaplingsReason='Could not read the Tree Saplings state.';
   showSecretModFeedback(secretTreeSaplingsReason,'bad');
  }
  installedSecretMod=loadCatalogMod(portableMod,function(){return window.external.GetPortableProductionModStatus();})||installedSecretMod;
  installedSecretMod=loadCatalogMod(wingMod,function(){return window.external.GetAerodynamicWingsModStatus();})||installedSecretMod;
  installedSecretMod=loadCatalogMod(craftingMod,function(){return window.external.GetBetterCraftingModStatus();})||installedSecretMod;
  try{
   var commandData=parseResult(window.external.GetDeveloperCommandsModStatus());
  if(commandData.Success){
   secretDeveloperCommandsInstalled=!!commandData.Installed;
   secretDeveloperCommandsNeedsUpdate=!!commandData.NeedsUpdate;
   commandUpgradePending=!!(commandData.AutoUpgradeCommands&&commandData.CanApply&&commandData.Installed&&commandData.NeedsUpdate);
   secretDeveloperCommandsMode=commandData.Mode==='everyone'?'everyone':'host';
   secretDeveloperCommandsError='';
   captureSecretCompatibility('commands',commandData);
   installedSecretMod=installedSecretMod||secretDeveloperCommandsInstalled;
  }else{
   secretDeveloperCommandsError=commandData.Error||'Unsupported SurvivalGame script state.';
   showSecretModFeedback(commandData.Error||'Could not read the host developer-command state.','bad');
  }
 }catch(e){
  secretDeveloperCommandsError='Could not read the SurvivalGame script state.';
  showSecretModFeedback('Could not read the host developer-command state.','bad');
 }
 try{
  var stackData=parseResult(window.external.GetStackSizeModifierModStatus());
  if(stackData.Success){
   secretStackSizeModifierInstalled=!!stackData.Installed;
   secretStackSizeModifierNeedsUpdate=!!stackData.NeedsUpdate;
   secretStackSizeModifierInstalledMode=String(stackData.Mode||'');
   captureSecretCompatibility('stackSize',stackData);
   installedSecretMod=installedSecretMod||secretStackSizeModifierInstalled;
  }else{
   secretStackSizeModifierCanApply=false;
   secretStackSizeModifierReason=stackData.Error||'Could not read the Stack Size Modifier state.';
   showSecretModFeedback(secretStackSizeModifierReason,'bad');
  }
 }catch(e){
  secretStackSizeModifierCanApply=false;
  secretStackSizeModifierReason='Could not read the Stack Size Modifier state.';
  showSecretModFeedback(secretStackSizeModifierReason,'bad');
 }
 try{
  var chemicalData=parseResult(window.external.GetChemicalFertilizerModStatus());
  if(chemicalData.Success){
   secretChemicalFertilizerInstalled=!!chemicalData.Installed;
   secretChemicalFertilizerNeedsUpdate=!!chemicalData.NeedsUpdate;
   captureSecretCompatibility('chemical',chemicalData);
   installedSecretMod=installedSecretMod||secretChemicalFertilizerInstalled;
  }else{
   showSecretModFeedback(chemicalData.Error||'Could not read the installed chemical-fertilizer state.','bad');
  }
 }catch(e){
  showSecretModFeedback('Could not read the installed chemical-fertilizer state.','bad');
 }
 try{
  var cannonData=parseResult(window.external.GetDualFluidCannonModStatus());
  if(cannonData.Success){
   secretDualFluidCannonInstalled=!!cannonData.Installed;
   secretDualFluidCannonNeedsUpdate=!!cannonData.NeedsUpdate;
   secretDualFluidCannonError='';
   captureSecretCompatibility('cannon',cannonData);
   installedSecretMod=installedSecretMod||secretDualFluidCannonInstalled;
  }else{
   secretDualFluidCannonError=cannonData.Error||'Unsupported cannon script state.';
   showSecretModFeedback(cannonData.Error||'Could not read the installed dual-fluid cannon state.','bad');
  }
 }catch(e){
  secretDualFluidCannonError='Could not read the cannon script state.';
  showSecretModFeedback('Could not read the installed dual-fluid cannon state.','bad');
 }
 if(installedSecretMod&&!secretModsEnabled){
  secretModsEnabled=true;
  try{window.external.SetSecretModsEnabled(true);}catch(ignore){}
 }
 renderSecretModsState();
}
function renderSecretModsState(){
 var control=document.getElementById('secretModsMaster');
 var row=document.getElementById('secretModsMasterRow');
 var status=document.getElementById('secretModsStatus');
 if(!control||!row||!status)return;
 control.className=secretModsEnabled?'secret-switch on':'secret-switch';
 control.setAttribute('aria-checked',secretModsEnabled?'true':'false');
 control.disabled=!!operationBusy||!!secretModBusy;
 row.className='secret-mod-row secret-master-row'+(secretModsEnabled?' enabled':'');
 status.className=secretModsEnabled?'secret-mods-status on':'secret-mods-status';
 status.getElementsByTagName('span')[0].innerText=secretModsEnabled?'SECRET PATCH SYSTEM ARMED':'SECRET PATCH SYSTEM OFFLINE';
 var locator=document.getElementById('resourceLocatorSwitch');
 var locatorRow=document.getElementById('resourceLocatorRow');
 var locatorState=document.getElementById('resourceLocatorState');
 if(locator&&locatorRow&&locatorState){
  locator.className=secretResourceLocatorInstalled?'secret-switch on':'secret-switch';
  locator.setAttribute('aria-checked',secretResourceLocatorInstalled?'true':'false');
  locator.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretResourceLocatorCanApply;
  var locatorUpdate=document.getElementById('resourceLocatorUpdate');if(locatorUpdate){locatorUpdate.style.display=secretResourceLocatorNeedsUpdate?'block':'none';locatorUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretResourceLocatorCanApply;}
  locatorRow.className='secret-mod-row secret-mod-card'+(secretResourceLocatorInstalled?' enabled':'')+((!secretModsEnabled||!secretResourceLocatorCanApply)?' locked':'');
  locatorState.innerText=secretModBusy&&secretModBusyTarget==='resource'?'APPLYING...':(gameRunning?'GAME RUNNING · CLOSE IT FIRST':(secretResourceLocatorNeedsUpdate&&secretResourceLocatorCompatibility!=='COMPATIBLE GAME UPDATE'?'UPDATE READY · DOT VISIBILITY FIX':compatibilityStateLabel(secretResourceLocatorInstalled,secretResourceLocatorCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('resourceLocatorReason',secretResourceLocatorInstalled,secretResourceLocatorCanApply,secretResourceLocatorReason);
 }
 var carrying=document.getElementById('fullSpeedCarryingSwitch');
 var carryingRow=document.getElementById('fullSpeedCarryingRow');
 var carryingState=document.getElementById('fullSpeedCarryingState');
 if(carrying&&carryingRow&&carryingState){
  carrying.className=secretFullSpeedCarryingInstalled?'secret-switch on':'secret-switch';
  carrying.setAttribute('aria-checked',secretFullSpeedCarryingInstalled?'true':'false');
  carrying.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretFullSpeedCarryingCanApply;
  var carryingUpdate=document.getElementById('fullSpeedCarryingUpdate');if(carryingUpdate){carryingUpdate.style.display=secretFullSpeedCarryingNeedsUpdate?'block':'none';carryingUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretFullSpeedCarryingCanApply;}
  carryingRow.className='secret-mod-row secret-mod-card'+(secretFullSpeedCarryingInstalled?' enabled':'')+((!secretModsEnabled||!secretFullSpeedCarryingCanApply)?' locked':'');
  carryingState.innerText=secretModBusy&&secretModBusyTarget==='carrying'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretFullSpeedCarryingNeedsUpdate?patchUpdateLabel(secretFullSpeedCarryingCompatibility):compatibilityStateLabel(secretFullSpeedCarryingInstalled,secretFullSpeedCarryingCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('fullSpeedCarryingReason',secretFullSpeedCarryingInstalled,secretFullSpeedCarryingCanApply,secretFullSpeedCarryingReason,secretFullSpeedCarryingNeedsUpdate||reapplyRequired(secretFullSpeedCarryingCompatibility));
 }
 var engines=document.getElementById('betterEnginesSwitch');
 var enginesRow=document.getElementById('betterEnginesRow');
 var enginesState=document.getElementById('betterEnginesState');
 if(engines&&enginesRow&&enginesState){
  engines.className=secretBetterEnginesInstalled?'secret-switch on':'secret-switch';
  engines.setAttribute('aria-checked',secretBetterEnginesInstalled?'true':'false');
  engines.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterEnginesCanApply;
  var enginesUpdate=document.getElementById('betterEnginesUpdate');if(enginesUpdate){enginesUpdate.style.display=secretBetterEnginesNeedsUpdate?'block':'none';enginesUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterEnginesCanApply;}
  enginesRow.className='secret-mod-row secret-mod-card'+(secretBetterEnginesInstalled?' enabled':'')+((!secretModsEnabled||!secretBetterEnginesCanApply)?' locked':'');
  enginesState.innerText=secretModBusy&&secretModBusyTarget==='engines'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretBetterEnginesNeedsUpdate?'UPDATE AVAILABLE':compatibilityStateLabel(secretBetterEnginesInstalled,secretBetterEnginesCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('betterEnginesReason',secretBetterEnginesInstalled,secretBetterEnginesCanApply,secretBetterEnginesReason);
 }
 var freezerBeehive=document.getElementById('betterFreezerBeehiveSwitch');
 var freezerBeehiveRow=document.getElementById('betterFreezerBeehiveRow');
 var freezerBeehiveState=document.getElementById('betterFreezerBeehiveState');
 if(freezerBeehive&&freezerBeehiveRow&&freezerBeehiveState){
  freezerBeehive.className=secretBetterFreezerBeehiveInstalled?'secret-switch on':'secret-switch';
  freezerBeehive.setAttribute('aria-checked',secretBetterFreezerBeehiveInstalled?'true':'false');
  freezerBeehive.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterFreezerBeehiveCanApply;
  var freezerBeehiveUpdate=document.getElementById('betterFreezerBeehiveUpdate');if(freezerBeehiveUpdate){freezerBeehiveUpdate.style.display=secretBetterFreezerBeehiveNeedsUpdate?'block':'none';freezerBeehiveUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterFreezerBeehiveCanApply;}
  freezerBeehiveRow.className='secret-mod-row secret-mod-card'+(secretBetterFreezerBeehiveInstalled?' enabled':'')+((!secretModsEnabled||!secretBetterFreezerBeehiveCanApply)?' locked':'');
  freezerBeehiveState.innerText=secretModBusy&&secretModBusyTarget==='freezerBeehive'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretBetterFreezerBeehiveNeedsUpdate?'UPDATE AVAILABLE':compatibilityStateLabel(secretBetterFreezerBeehiveInstalled,secretBetterFreezerBeehiveCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('betterFreezerBeehiveReason',secretBetterFreezerBeehiveInstalled,secretBetterFreezerBeehiveCanApply,secretBetterFreezerBeehiveReason);
 }
 var plasma=document.getElementById('betterPlasmaDrillsSwitch');
 var plasmaUpdate=document.getElementById('betterPlasmaDrillsUpdate');
 var plasmaRow=document.getElementById('betterPlasmaDrillsRow');
 var plasmaState=document.getElementById('betterPlasmaDrillsState');
 if(plasma&&plasmaRow&&plasmaState){
  plasma.className=secretBetterPlasmaDrillsInstalled?'secret-switch on':'secret-switch';
  plasma.setAttribute('aria-checked',secretBetterPlasmaDrillsInstalled?'true':'false');
  plasma.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterPlasmaDrillsCanApply;
  if(plasmaUpdate){plasmaUpdate.style.display=secretBetterPlasmaDrillsNeedsUpdate?'block':'none';plasmaUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretBetterPlasmaDrillsCanApply;}
  plasmaRow.className='secret-mod-row secret-mod-card'+(secretBetterPlasmaDrillsInstalled?' enabled':'')+((!secretModsEnabled||!secretBetterPlasmaDrillsCanApply)?' locked':'');
  plasmaState.innerText=secretModBusy&&secretModBusyTarget==='plasma'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretBetterPlasmaDrillsNeedsUpdate?patchUpdateLabel(secretBetterPlasmaDrillsCompatibility):compatibilityStateLabel(secretBetterPlasmaDrillsInstalled,secretBetterPlasmaDrillsCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('betterPlasmaDrillsReason',secretBetterPlasmaDrillsInstalled,secretBetterPlasmaDrillsCanApply,secretBetterPlasmaDrillsReason,secretBetterPlasmaDrillsNeedsUpdate||reapplyRequired(secretBetterPlasmaDrillsCompatibility));
 }
  var detector=document.getElementById('raidDetectorSwitch');
  var detectorUpdate=document.getElementById('raidDetectorUpdate');
  var detectorRow=document.getElementById('raidDetectorRow');
 var detectorState=document.getElementById('raidDetectorState');
 if(detector&&detectorRow&&detectorState){
  detector.className=secretRaidDetectorInstalled?'secret-switch on':'secret-switch';
   detector.setAttribute('aria-checked',secretRaidDetectorInstalled?'true':'false');
   detector.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretRaidDetectorCanApply;
   if(detectorUpdate){detectorUpdate.style.display=secretRaidDetectorNeedsUpdate?'block':'none';detectorUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretRaidDetectorCanApply;}
   detectorRow.className='secret-mod-row secret-mod-card'+(secretRaidDetectorInstalled?' enabled':'')+((!secretModsEnabled||!secretRaidDetectorCanApply)?' locked':'');
   detectorState.innerText=secretModBusy&&secretModBusyTarget==='detector'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretRaidDetectorNeedsUpdate?patchUpdateLabel(secretRaidDetectorCompatibility):compatibilityStateLabel(secretRaidDetectorInstalled,secretRaidDetectorCompatibility,'NOT INSTALLED')));
   renderCompatibilityReason('raidDetectorReason',secretRaidDetectorInstalled,secretRaidDetectorCanApply,secretRaidDetectorReason,secretRaidDetectorNeedsUpdate||reapplyRequired(secretRaidDetectorCompatibility));
  }
  var wirelessPipe=document.getElementById('wirelessVacuumPipeSwitch');
  var wirelessPipeRow=document.getElementById('wirelessVacuumPipeRow');
  var wirelessPipeState=document.getElementById('wirelessVacuumPipeState');
  var wirelessPipeUpdate=document.getElementById('wirelessVacuumPipeUpdate');
  if(wirelessPipe&&wirelessPipeRow&&wirelessPipeState){
   wirelessPipe.className=secretWirelessVacuumPipeInstalled?'secret-switch on':'secret-switch';
   wirelessPipe.setAttribute('aria-checked',secretWirelessVacuumPipeInstalled?'true':'false');
   wirelessPipe.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretWirelessVacuumPipeCanApply;
   if(wirelessPipeUpdate){wirelessPipeUpdate.style.display=secretWirelessVacuumPipeNeedsUpdate?'block':'none';wirelessPipeUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretWirelessVacuumPipeCanApply;}
   wirelessPipeRow.className='secret-mod-row secret-mod-card'+(secretWirelessVacuumPipeInstalled?' enabled':'')+((!secretModsEnabled||!secretWirelessVacuumPipeCanApply)?' locked':'');
   var wirelessLabel=compatibilityStateLabel(secretWirelessVacuumPipeInstalled,secretWirelessVacuumPipeCompatibility,'NOT INSTALLED');
   if(!secretWirelessVacuumPipeInstalled&&!secretWirelessVacuumPipeCanApply){
    var wirelessReason=String(secretWirelessVacuumPipeReason||'').toLowerCase();
    if(secretWirelessVacuumPipeCompatibility==='PARTIAL PATCH - REPAIR REQUIRED')wirelessLabel='PARTIAL PATCH \u2014 REPAIR REQUIRED';
    else if(wirelessReason.indexOf('atlas')>=0||wirelessReason.indexOf('icon')>=0)wirelessLabel='UNSUPPORTED ICON ATLAS';
    else if(secretWirelessVacuumPipeCompatibility!=='PARTIAL PATCH - REPAIR REQUIRED')wirelessLabel='UNSUPPORTED PIPE CODE';
   }
   wirelessPipeState.innerText=secretModBusy&&secretModBusyTarget==='wirelessPipe'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretWirelessVacuumPipeNeedsUpdate?patchUpdateLabel(secretWirelessVacuumPipeCompatibility):wirelessLabel));
   renderCompatibilityReason('wirelessVacuumPipeReason',secretWirelessVacuumPipeInstalled,secretWirelessVacuumPipeCanApply,secretWirelessVacuumPipeReason,secretWirelessVacuumPipeNeedsUpdate||reapplyRequired(secretWirelessVacuumPipeCompatibility));
  }
   var networkStorage=document.getElementById('networkStorageChestSwitch');
   var networkStorageUpdate=document.getElementById('networkStorageChestUpdate');
   var networkStorageRow=document.getElementById('networkStorageChestRow');
  var networkStorageState=document.getElementById('networkStorageChestState');
  if(networkStorage&&networkStorageRow&&networkStorageState){
   networkStorage.className=secretNetworkStorageChestInstalled?'secret-switch on':'secret-switch';
    networkStorage.setAttribute('aria-checked',secretNetworkStorageChestInstalled?'true':'false');
    networkStorage.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretNetworkStorageChestCanApply;
    if(networkStorageUpdate){networkStorageUpdate.style.display=secretNetworkStorageChestNeedsUpdate?'block':'none';networkStorageUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretNetworkStorageChestCanApply;}
   networkStorageRow.className='secret-mod-row secret-mod-card'+(secretNetworkStorageChestInstalled?' enabled':'')+((!secretModsEnabled||!secretNetworkStorageChestCanApply)?' locked':'');
    networkStorageState.innerText=secretModBusy&&secretModBusyTarget==='networkStorage'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretNetworkStorageChestNeedsUpdate?patchUpdateLabel(secretNetworkStorageChestCompatibility):compatibilityStateLabel(secretNetworkStorageChestInstalled,secretNetworkStorageChestCompatibility,'NOT INSTALLED')));
   renderCompatibilityReason('networkStorageChestReason',secretNetworkStorageChestInstalled,secretNetworkStorageChestCanApply,secretNetworkStorageChestReason,secretNetworkStorageChestNeedsUpdate||reapplyRequired(secretNetworkStorageChestCompatibility));
  }
  var treeSaplings=document.getElementById('treeSaplingsSwitch');
  var treeSaplingsUpdate=document.getElementById('treeSaplingsUpdate');
  var treeSaplingsRow=document.getElementById('treeSaplingsRow');
  var treeSaplingsState=document.getElementById('treeSaplingsState');
  if(treeSaplings&&treeSaplingsRow&&treeSaplingsState){
   treeSaplings.className=secretTreeSaplingsInstalled?'secret-switch on':'secret-switch';
   treeSaplings.setAttribute('aria-checked',secretTreeSaplingsInstalled?'true':'false');
   treeSaplings.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretTreeSaplingsCanApply;
   if(treeSaplingsUpdate){treeSaplingsUpdate.style.display=secretTreeSaplingsNeedsUpdate?'block':'none';treeSaplingsUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretTreeSaplingsCanApply;}
   treeSaplingsRow.className='secret-mod-row secret-mod-card'+(secretTreeSaplingsInstalled?' enabled':'')+((!secretModsEnabled||!secretTreeSaplingsCanApply)?' locked':'');
   treeSaplingsState.innerText=secretModBusy&&secretModBusyTarget==='treeSaplings'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretTreeSaplingsNeedsUpdate?patchUpdateLabel(secretTreeSaplingsCompatibility):compatibilityStateLabel(secretTreeSaplingsInstalled,secretTreeSaplingsCompatibility,'NOT INSTALLED')));
   renderCompatibilityReason('treeSaplingsReason',secretTreeSaplingsInstalled,secretTreeSaplingsCanApply,secretTreeSaplingsReason,secretTreeSaplingsNeedsUpdate||reapplyRequired(secretTreeSaplingsCompatibility));
  }
  renderCatalogMod(portableMod);
  renderCatalogMod(wingMod);
  renderCatalogMod(craftingMod);
  var revival=document.getElementById('revivalBuffSwitch');
 var revivalRow=document.getElementById('revivalBuffRow');
 var revivalState=document.getElementById('revivalBuffState');
 if(revival&&revivalRow&&revivalState){
  revival.className=secretRevivalBuffInstalled?'secret-switch on':'secret-switch';
  revival.setAttribute('aria-checked',secretRevivalBuffInstalled?'true':'false');
  revival.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretRevivalBuffCanApply;
  var revivalUpdate=document.getElementById('revivalBuffUpdate');if(revivalUpdate){revivalUpdate.style.display=secretRevivalBuffNeedsUpdate?'block':'none';revivalUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretRevivalBuffCanApply;}
  revivalRow.className='secret-mod-row secret-mod-card'+(secretRevivalBuffInstalled?' enabled':'')+((!secretModsEnabled||!secretRevivalBuffCanApply)?' locked':'');
  revivalState.innerText=secretModBusy&&secretModBusyTarget==='revival'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretRevivalBuffNeedsUpdate?'UPDATE AVAILABLE':compatibilityStateLabel(secretRevivalBuffInstalled,secretRevivalBuffCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('revivalBuffReason',secretRevivalBuffInstalled,secretRevivalBuffCanApply,secretRevivalBuffReason);
 }
  var commands=document.getElementById('developerCommandsSwitch');
  var commandOptions=document.getElementById('developerCommandsOptions');
  var commandUpdate=document.getElementById('developerCommandsUpdate');
 var commandsRow=document.getElementById('developerCommandsRow');
 var commandsState=document.getElementById('developerCommandsState');
 if(commands&&commandsRow&&commandsState){
  commands.className=secretDeveloperCommandsInstalled?'secret-switch on':'secret-switch';
  commands.setAttribute('aria-checked',secretDeveloperCommandsInstalled?'true':'false');
  commands.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!!secretDeveloperCommandsError||!secretDeveloperCommandsCanApply;
  if(commandUpdate){commandUpdate.style.display=secretDeveloperCommandsNeedsUpdate?'block':'none';commandUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!!secretDeveloperCommandsError||!secretDeveloperCommandsCanApply;}
  if(commandOptions)commandOptions.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!!secretDeveloperCommandsError||!secretDeveloperCommandsCanApply;
  commandsRow.className='secret-mod-row secret-mod-card'+(secretDeveloperCommandsInstalled?' enabled':'')+((!secretModsEnabled||secretDeveloperCommandsError||!secretDeveloperCommandsCanApply)?' locked':'');
  commandsState.innerText=secretModBusy&&secretModBusyTarget==='commands'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretDeveloperCommandsError?'UNSUPPORTED FILE - NO CHANGES':(secretDeveloperCommandsNeedsUpdate?'UPDATE AVAILABLE':compatibilityStateLabel(secretDeveloperCommandsInstalled,secretDeveloperCommandsCompatibility,'NOT INSTALLED'))));
  renderCompatibilityReason('developerCommandsReason',secretDeveloperCommandsInstalled,secretDeveloperCommandsCanApply,secretDeveloperCommandsReason);
 }
 var stackSizeOptions=document.getElementById('stackSizeModifierOptions');
 var stackSizeUpdate=document.getElementById('stackSizeModifierUpdate');
 var stackSizeSwitch=document.getElementById('stackSizeModifierSwitch');
 var stackSizeRow=document.getElementById('stackSizeModifierRow');
 var stackSizeState=document.getElementById('stackSizeModifierState');
 var stackSizeReason=document.getElementById('stackSizeModifierReason');
 if(stackSizeOptions&&stackSizeSwitch&&stackSizeRow&&stackSizeState){
  stackSizeOptions.disabled=!!operationBusy||!!secretModBusy;
  stackSizeSwitch.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretStackSizeModifierCanApply;
  stackSizeSwitch.className=secretStackSizeModifierInstalled?'secret-switch on':'secret-switch';
  stackSizeSwitch.setAttribute('aria-checked',secretStackSizeModifierInstalled?'true':'false');
  if(stackSizeUpdate){stackSizeUpdate.style.display=secretStackSizeModifierNeedsUpdate?'block':'none';stackSizeUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretStackSizeModifierCanApply;}
  stackSizeRow.className='secret-mod-row secret-mod-card'+(secretStackSizeModifierInstalled?' enabled':'')+((!secretModsEnabled||!secretStackSizeModifierCanApply)?' locked':'');
  var stackCatalogChanged=secretStackSizeModifierNeedsUpdate&&String(secretStackSizeModifierReason||'').toLowerCase().indexOf('item catalog')>=0;
  stackSizeState.innerText=secretModBusy&&secretModBusyTarget==='stackSize'?'APPLYING STACK PROFILE...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(!secretStackSizeModifierCanApply?compatibilityStateLabel(false,secretStackSizeModifierCompatibility,'STACK PATCH CONFLICT'):(secretStackSizeModifierNeedsUpdate?(stackCatalogChanged?'UPDATE REQUIRED - ITEM CATALOG CHANGED':'STACK COVERAGE UPDATE AVAILABLE'):compatibilityStateLabel(secretStackSizeModifierInstalled,secretStackSizeModifierCompatibility,'NOT INSTALLED'))));
  if(stackSizeReason){
   var stackReason=stackSizeModifierWarning||secretStackSizeModifierReason||'';
   var stackShow=!!stackReason&&(!secretStackSizeModifierInstalled||!secretStackSizeModifierCanApply||secretStackSizeModifierNeedsUpdate);
   stackSizeReason.className=stackShow?'secret-compat-reason show':'secret-compat-reason';
   stackSizeReason.innerText=stackShow?stackReason:'';
  }
 }
 var chemical=document.getElementById('chemicalFertilizerSwitch');
 var chemicalRow=document.getElementById('chemicalFertilizerRow');
 var chemicalState=document.getElementById('chemicalFertilizerState');
 if(chemical&&chemicalRow&&chemicalState){
  chemical.className=secretChemicalFertilizerInstalled?'secret-switch on':'secret-switch';
  chemical.setAttribute('aria-checked',secretChemicalFertilizerInstalled?'true':'false');
  chemical.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretChemicalFertilizerCanApply;
  var chemicalUpdate=document.getElementById('chemicalFertilizerUpdate');if(chemicalUpdate){chemicalUpdate.style.display=secretChemicalFertilizerNeedsUpdate?'block':'none';chemicalUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!secretChemicalFertilizerCanApply;}
  chemicalRow.className='secret-mod-row secret-mod-card'+(secretChemicalFertilizerInstalled?' enabled':'')+((!secretModsEnabled||!secretChemicalFertilizerCanApply)?' locked':'');
  chemicalState.innerText=secretModBusy&&secretModBusyTarget==='chemical'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretChemicalFertilizerNeedsUpdate?'UPDATE AVAILABLE':compatibilityStateLabel(secretChemicalFertilizerInstalled,secretChemicalFertilizerCompatibility,'NOT INSTALLED')));
  renderCompatibilityReason('chemicalFertilizerReason',secretChemicalFertilizerInstalled,secretChemicalFertilizerCanApply,secretChemicalFertilizerReason);
 }
 var cannon=document.getElementById('dualFluidCannonSwitch');
 var cannonRow=document.getElementById('dualFluidCannonRow');
 var cannonState=document.getElementById('dualFluidCannonState');
 if(cannon&&cannonRow&&cannonState){
  cannon.className=secretDualFluidCannonInstalled?'secret-switch on':'secret-switch';
  cannon.setAttribute('aria-checked',secretDualFluidCannonInstalled?'true':'false');
  cannon.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!!secretDualFluidCannonError||!secretDualFluidCannonCanApply;
  var cannonUpdate=document.getElementById('dualFluidCannonUpdate');if(cannonUpdate){cannonUpdate.style.display=secretDualFluidCannonNeedsUpdate?'block':'none';cannonUpdate.disabled=operationBusy||!secretModsEnabled||secretModBusy||!!gameRunning||!!secretDualFluidCannonError||!secretDualFluidCannonCanApply;}
  cannonRow.className='secret-mod-row secret-mod-card'+(secretDualFluidCannonInstalled?' enabled':'')+((!secretModsEnabled||secretDualFluidCannonError||!secretDualFluidCannonCanApply)?' locked':'');
  cannonState.innerText=secretModBusy&&secretModBusyTarget==='cannon'?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':(secretDualFluidCannonError?'UNSUPPORTED FILE - NO CHANGES':(secretDualFluidCannonNeedsUpdate?'UPDATE AVAILABLE':(secretDualFluidCannonInstalled?(secretChemicalFertilizerInstalled?'INSTALLED':'DEPENDENCY MISSING - REPAIR REQUIRED'):compatibilityStateLabel(false,secretDualFluidCannonCompatibility,(secretChemicalFertilizerInstalled?'NOT INSTALLED':'READY - INSTALLS FERTILIZER'))))));
  renderCompatibilityReason('dualFluidCannonReason',secretDualFluidCannonInstalled,secretDualFluidCannonCanApply,secretDualFluidCannonReason);
 }
 var count=document.getElementById('secretModCount');
 var headCount=document.getElementById('secretModHeadCount');
  if(count){
   var active=(portableMod.installed?1:0)+(wingMod.installed?1:0)+(craftingMod.installed?1:0)+(secretResourceLocatorInstalled?1:0)+(secretFullSpeedCarryingInstalled?1:0)+(secretBetterEnginesInstalled?1:0)+(secretBetterFreezerBeehiveInstalled?1:0)+(secretBetterPlasmaDrillsInstalled?1:0)+(secretRaidDetectorInstalled?1:0)+(secretTreeSaplingsInstalled?1:0)+(secretWirelessVacuumPipeInstalled?1:0)+(secretNetworkStorageChestInstalled?1:0)+(secretRevivalBuffInstalled?1:0)+(secretDeveloperCommandsInstalled?1:0)+(secretChemicalFertilizerInstalled?1:0)+(secretDualFluidCannonInstalled?1:0)+(secretStackSizeModifierInstalled?1:0);
   count.innerText=active+' ACTIVE \u00b7 17 AVAILABLE';
   if(headCount)headCount.innerText=active+' ACTIVE / 17 AVAILABLE';
  }
  renderAllGameplayModsControl();
  filterSecretMods();
 }
 function gameplayModSnapshot(){
  var mods=[
   {key:'resource-locator',name:'Resource Locator Dots',installed:secretResourceLocatorInstalled,update:secretResourceLocatorNeedsUpdate,can:secretResourceLocatorCanApply,reason:secretResourceLocatorReason},
   {key:'revival-buffs',name:'Revival Buff Recovery',installed:secretRevivalBuffInstalled,update:secretRevivalBuffNeedsUpdate,can:secretRevivalBuffCanApply,reason:secretRevivalBuffReason},
   {key:'full-speed-carrying',name:'Full-Speed Carrying',installed:secretFullSpeedCarryingInstalled,update:secretFullSpeedCarryingNeedsUpdate,can:secretFullSpeedCarryingCanApply,reason:secretFullSpeedCarryingReason},
   {key:'better-engines',name:'Better Engines',installed:secretBetterEnginesInstalled,update:secretBetterEnginesNeedsUpdate,can:secretBetterEnginesCanApply,reason:secretBetterEnginesReason},
   {key:'better-freezer-beehive',name:'Better Freezer & Beehive',installed:secretBetterFreezerBeehiveInstalled,update:secretBetterFreezerBeehiveNeedsUpdate,can:secretBetterFreezerBeehiveCanApply,reason:secretBetterFreezerBeehiveReason},
   {key:'better-plasma-drills',name:'Better Plasma Drills',installed:secretBetterPlasmaDrillsInstalled,update:secretBetterPlasmaDrillsNeedsUpdate,can:secretBetterPlasmaDrillsCanApply,reason:secretBetterPlasmaDrillsReason},
   {key:'chemical-fertilizer',name:'Chemical Fertilizer Splash',installed:secretChemicalFertilizerInstalled,update:secretChemicalFertilizerNeedsUpdate,can:secretChemicalFertilizerCanApply,reason:secretChemicalFertilizerReason},
   {key:'dual-fluid-cannon',name:'Dual-Fluid Water Cannon',installed:secretDualFluidCannonInstalled,update:secretDualFluidCannonNeedsUpdate,can:secretDualFluidCannonCanApply&&!secretDualFluidCannonError,reason:secretDualFluidCannonReason||secretDualFluidCannonError},
   {key:'raid-detector',name:'Raid Detector',installed:secretRaidDetectorInstalled,update:secretRaidDetectorNeedsUpdate,can:secretRaidDetectorCanApply,reason:secretRaidDetectorReason},
   {key:'tree-saplings',name:'Tree Saplings',installed:secretTreeSaplingsInstalled,update:secretTreeSaplingsNeedsUpdate,can:secretTreeSaplingsCanApply,reason:secretTreeSaplingsReason},
   portableMod,wingMod,craftingMod,
   {key:'wireless-vacuum-pipe',name:'Wireless Vacuum Pipe',installed:secretWirelessVacuumPipeInstalled,update:secretWirelessVacuumPipeNeedsUpdate,can:secretWirelessVacuumPipeCanApply,reason:secretWirelessVacuumPipeReason},
   {key:'network-storage-chest',name:'Network Storage Chest',installed:secretNetworkStorageChestInstalled,update:secretNetworkStorageChestNeedsUpdate,can:secretNetworkStorageChestCanApply,reason:secretNetworkStorageChestReason}
  ];
  return mods;
 }
 function allGameplayModsState(){
  var mods=gameplayModSnapshot(),active=0,pending=0,eligible=0,skipped=0;
  for(var i=0;i<mods.length;i++){
   var mod=mods[i];
   if(mod.installed)active++;
   var compatible=(mod.installed&&!mod.update)||!!mod.can;
   if(!compatible){skipped++;continue;}
   eligible++;
   if(!mod.installed||mod.update)pending++;
  }
  return {mods:mods,active:active,pending:pending,eligible:eligible,skipped:skipped,state:active===0?'off':(eligible>0&&pending===0?'on':'mixed')};
 }
 function renderAllGameplayModsControl(){
  var button=document.getElementById('allGameplayModsSwitch');
  var skipped=document.getElementById('allGameplayModsSkipped');
  if(!button||!skipped)return;
  var summary=allGameplayModsState();
  var busyNow=!!secretGameplayBatchBusy;
  button.className='secret-all-switch '+summary.state+(busyNow?' busy':'');
  button.setAttribute('aria-checked',summary.state==='mixed'?'mixed':(summary.state==='on'?'true':'false'));
  button.setAttribute('aria-label',summary.state==='on'?'Remove all installed gameplay mods':'Enable all compatible gameplay mods');
  button.disabled=!!gameRunning||!!operationBusy||!!secretModBusy||busyNow;
  skipped.className='secret-all-skipped'+(summary.skipped?' show':'');
  skipped.innerText=summary.skipped?summary.skipped+' SKIPPED':'';
 }
 function appendGameplayBatchLine(container,outcome,name,reason){
  var line=document.createElement('div');
  var state=outcome==='FAILED'?'bad':(outcome==='SKIPPED'?'skip':(outcome==='NOT ATTEMPTED'?'idle':'good'));
  line.className='gameplay-batch-line '+state;
  var label=document.createElement('b');label.innerText=outcome;
  var copy=document.createElement('span');copy.innerText=name+(reason?' - '+reason:'');
  line.appendChild(label);line.appendChild(copy);container.appendChild(line);
 }
 function toggleAllGameplayMods(){
  if(operationBusy||secretModBusy||secretGameplayBatchBusy)return;
  if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing gameplay mods.','bad');return;}
  var summary=allGameplayModsState();
  if(summary.state==='on')openGameplayBatchDanger();
  else openGameplayBatchInstall(summary);
 }
 function openGameplayBatchInstall(summary){
  summary=summary||allGameplayModsState();
  var installs=0,updates=0,active=0,skips=0;
  var list=document.getElementById('gameplayBatchPreviewList');list.innerHTML='';
  for(var i=0;i<summary.mods.length;i++){
   var mod=summary.mods[i],outcome,reason='';
   if(mod.installed&&!mod.update){outcome='ALREADY ACTIVE';active++;reason='No file change needed.';}
   else if(mod.can&&mod.installed&&mod.update){outcome='UPDATE';updates++;reason='A verified patch-definition update is ready.';}
   else if(mod.can&&!mod.installed){outcome='INSTALL';installs++;reason='Compatible and ready.';}
   else{outcome='SKIPPED';skips++;reason=mod.reason||'Required game code is not currently compatible.';}
  if(mod===portableMod&&outcome==='INSTALL')reason='Two save parts. Keep installed while saves use either machine.';
  if(mod===wingMod&&outcome==='INSTALL')reason='15 custom parts. Keep installed while saves use wings.';
  if(mod===wingMod&&outcome==='ALREADY ACTIVE'&&wingMod.paused)reason='Flight will stay paused.';
   appendGameplayBatchLine(list,outcome,mod.name,reason);
  }
  document.getElementById('gameplayBatchInstallCount').innerText=installs;
  document.getElementById('gameplayBatchUpdateCount').innerText=updates;
  document.getElementById('gameplayBatchActiveCount').innerText=active;
 document.getElementById('gameplayBatchSkipCount').innerText=skips;
  document.getElementById('gameplayBatchInstallConfirm').disabled=false;
  document.getElementById('gameplayBatchInstallModal').className='hotfix-modal gameplay-batch-modal show';
  scheduleMachineryScrollbars();
  window.setTimeout(scheduleMachineryScrollbars,380);
  window.setTimeout(function(){document.getElementById('gameplayBatchInstallConfirm').focus();},30);
 }
function closeGameplayBatchInstall(){document.getElementById('gameplayBatchInstallModal').className='hotfix-modal gameplay-batch-modal';scheduleMachineryScrollbars();}
 function gameplayBatchInstallBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('gameplayBatchInstallModal'))closeGameplayBatchInstall();}
 function confirmEnableAllGameplayMods(){
  closeGameplayBatchInstall();
  secretGameplayBatchAutoArmed=!secretModsEnabled;
  if(secretGameplayBatchAutoArmed){secretModsEnabled=true;try{window.external.SetSecretModsEnabled(true);}catch(ignore){}}
  runGameplayModsBatch(true);
 }
function installedSaveSensitiveGameplayMods(){
 var risks=[];
 if(portableMod.installed)risks.push('Portable Production - empty and remove both machines from every save, inventory, storage container and Craftbot queue.');
 if(wingMod.installed)risks.push('Aerodynamic Wings - back up saves and clear all wings from creations, storage, inventories and queues.');
  if(secretTreeSaplingsInstalled)risks.push('Tree Saplings - remove every sapling item and planted sapling; grown native trees are safe.');
  if(secretNetworkStorageChestInstalled)risks.push('Network Storage Chest - remove every custom chest part.');
  if(secretWirelessVacuumPipeInstalled)risks.push('Wireless Vacuum Pipe - remove every custom wireless pipe part.');
  if(secretRaidDetectorInstalled)risks.push('Raid Detector - remove every detector part.');
  if(secretBetterPlasmaDrillsInstalled)risks.push('Better Plasma Drills - remove or downgrade all level 4 and 5 drills.');
  if(secretDualFluidCannonInstalled)risks.push('Dual-Fluid Water Cannon - disconnect its chemical input before restoring vanilla limits.');
  return risks;
 }
 function openGameplayBatchDanger(){
  var risks=installedSaveSensitiveGameplayMods(),list=document.getElementById('gameplayBatchRiskList');list.innerHTML='';
  for(var i=0;i<risks.length;i++){var item=document.createElement('li');item.innerText=risks[i];list.appendChild(item);}
  if(!risks.length){var safe=document.createElement('li');safe.innerText='No installed custom-UUID gameplay parts were detected.';list.appendChild(safe);}
  var ack=document.getElementById('gameplayBatchDangerAck');ack.checked=false;
  document.getElementById('gameplayBatchDangerAckWrap').style.display=risks.length?'block':'none';
  document.getElementById('gameplayBatchDangerConfirm').disabled=risks.length>0;
  document.getElementById('gameplayBatchDangerModal').className='hotfix-modal gameplay-batch-modal gameplay-batch-danger show';
  window.setTimeout(function(){document.getElementById('gameplayBatchDangerCancel').focus();},30);
 }
 function updateGameplayBatchDangerConfirm(){document.getElementById('gameplayBatchDangerConfirm').disabled=!document.getElementById('gameplayBatchDangerAck').checked;}
 function closeGameplayBatchDanger(){document.getElementById('gameplayBatchDangerModal').className='hotfix-modal gameplay-batch-modal gameplay-batch-danger';document.getElementById('gameplayBatchDangerAck').checked=false;}
 function gameplayBatchDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('gameplayBatchDangerModal'))closeGameplayBatchDanger();}
 function confirmDisableAllGameplayMods(){
  if(document.getElementById('gameplayBatchDangerAckWrap').style.display!=='none'&&!document.getElementById('gameplayBatchDangerAck').checked)return;
  closeGameplayBatchDanger();secretGameplayBatchAutoArmed=false;runGameplayModsBatch(false);
 }
 function runGameplayModsBatch(enabled,completed,suppressResult){
  secretGameplayBatchBusy=true;secretModBusy=true;secretModBusyTarget='batch';operationBusy=true;
  showSecretModFeedback(enabled?'INSTALLING ALL COMPATIBLE GAMEPLAY MODS...':'REMOVING GAMEPLAY MODS IN SAVE-SAFE ORDER...','working');
  renderSecretModsState();applyGameLock(gameRunning);
  beginGamePatchOperation('all-gameplay-mods',enabled,'',function(data){
   secretGameplayBatchBusy=false;secretModBusy=false;secretModBusyTarget='';operationBusy=false;
   if(data.Cancelled){
    if(enabled&&secretGameplayBatchAutoArmed){secretModsEnabled=false;try{window.external.SetSecretModsEnabled(false);}catch(ignore){}}
    secretGameplayBatchAutoArmed=false;showSecretModFeedback('No gameplay mods were changed because administrator permission was cancelled.','show');
    applyGameLock(gameRunning);renderSecretModsState();if(completed)completed(false,data);return;
   }
   secretGameplayBatchAutoArmed=false;
   if(data.BackupPath)lastGameBackupPath=data.BackupPath;
   applyGameplayBatchState(data);applyGameLock(gameRunning);renderSecretModsState();
   if(!suppressResult)showGameplayBatchResult(data,enabled);
   if(completed)completed(!!data.Success,data);
  },'The gameplay batch coordinator did not return a result.');
 }
 function showGameplayBatchResult(data,enabled){
  var items=data&&data.BatchItems?data.BatchItems:[];
  var counts={'INSTALLED':0,'UPDATED':0,'ALREADY ACTIVE':0,'SKIPPED':0,'FAILED':0,'REMOVED':0,'NOT ATTEMPTED':0};
  var list=document.getElementById('gameplayBatchResultList');list.innerHTML='';
  for(var i=0;i<items.length;i++){var item=items[i]||{};counts[item.Outcome]=(counts[item.Outcome]||0)+1;appendGameplayBatchLine(list,item.Outcome||'FAILED',item.Name||item.Key||'Unknown mod',item.Reason||'');}
  if(!items.length)appendGameplayBatchLine(list,data&&data.Success?'ALREADY ACTIVE':'FAILED','Gameplay batch',data&&data.Error?data.Error:'No patch operation was required.');
  var stats=document.getElementById('gameplayBatchResultStats');stats.innerHTML='';
  var shown=enabled?[['INSTALLED',counts['INSTALLED']],['UPDATED',counts['UPDATED']],['ACTIVE',counts['ALREADY ACTIVE']],['SKIPPED',counts['SKIPPED']],['FAILED',counts['FAILED']]]:[['REMOVED',counts['REMOVED']],['FAILED',counts['FAILED']],['NOT ATTEMPTED',counts['NOT ATTEMPTED']]];
  for(var j=0;j<shown.length;j++){var box=document.createElement('div');box.className='gameplay-batch-stat';var label=document.createElement('b');label.innerText=shown[j][0];var number=document.createElement('strong');number.innerText=shown[j][1];box.appendChild(label);box.appendChild(number);stats.appendChild(box);}
  document.getElementById('gameplayBatchResultTitle').innerText=data&&data.Success?'GAMEPLAY BATCH COMPLETE':'GAMEPLAY BATCH NEEDS ATTENTION';
  document.getElementById('gameplayBatchResultSubtitle').innerText=data&&data.CompatibilityState?data.CompatibilityState:'VERIFIED PATCH REPORT';
  document.getElementById('gameplayBatchResultModal').className='hotfix-modal gameplay-batch-modal gameplay-batch-result show';
  scheduleMachineryScrollbars();
  window.setTimeout(scheduleMachineryScrollbars,380);
  window.setTimeout(function(){document.getElementById('gameplayBatchResultClose').focus();},30);
 }
 function closeGameplayBatchResult(){document.getElementById('gameplayBatchResultModal').className='hotfix-modal gameplay-batch-modal gameplay-batch-result';scheduleMachineryScrollbars();}
 function gameplayBatchResultBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('gameplayBatchResultModal'))closeGameplayBatchResult();}
 function setSecretCategory(category,button){
 secretModCategory=category||'all';
 var buttons=document.getElementsByClassName('secret-category');
 for(var i=0;i<buttons.length;i++)buttons[i].className='secret-category'+(buttons[i]===button?' active':'');
 filterSecretMods();
}
function filterSecretMods(){
 var input=document.getElementById('secretModSearch');
 var list=document.getElementById('secretModsList');
 var empty=document.getElementById('secretModsEmpty');
 if(!list||!empty)return;
 var query=input?String(input.value||'').toLowerCase().replace(/^\s+|\s+$/g,''):'';
 var rows=list.getElementsByTagName('div');
 var shown=0;
 for(var i=0;i<rows.length;i++){
  var row=rows[i];
  if((' '+row.className+' ').indexOf(' secret-mod-card ')<0)continue;
  var haystack=String(row.getAttribute('data-search')||'').toLowerCase();
  var categories=' '+String(row.getAttribute('data-category')||'')+' ';
  var categoryMatch=secretModCategory==='all'||categories.indexOf(' '+secretModCategory+' ')>=0;
  var visible=categoryMatch&&(!query||haystack.indexOf(query)>=0);
  row.style.display=visible?'flex':'none';
  if(visible)shown++;
 }
 empty.style.display=shown?'none':'block';
 scheduleMachineryScrollbars();
}
function showSecretModFeedback(message,type){
 var feedback=document.getElementById('secretModsFeedback');
 if(!feedback)return;
 feedback.className=message?'secret-mods-feedback '+(type||'show'):'secret-mods-feedback';
 feedback.innerText=message||'';
}
function toggleSecretMods(e){
 e=e||window.event;
 e.cancelBubble=true;
 if(operationBusy||tutorialActive)return false;
 var layer=document.getElementById('secretModsLayer');
 if(layer.className.indexOf(' show')>=0){closeSecretMods();return false;}
 closeSaveMenu();closeHotfixConfirm();
 document.getElementById('secretModsTrigger').className='window-emblem secret-trigger armed';
 layer.className='secret-mods-layer show';
 scheduleMachineryScrollbars();
 window.setTimeout(scheduleMachineryScrollbars,280);
 window.setTimeout(function(){var search=document.getElementById('secretModSearch');if(search)search.focus();},170);
 return false;
}
function closeSecretMods(){
 document.getElementById('secretModsLayer').className='secret-mods-layer';
 document.getElementById('secretModsTrigger').className='window-emblem secret-trigger';
 scheduleMachineryScrollbars();
}
function secretModsBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('secretModsLayer'))closeSecretMods();
}
function toggleSecretModsEnabled(){
 if(operationBusy||secretModBusy)return;
 if(secretModsEnabled&&portableMod.installed){openPortableProductionDangerConfirm('masterOff');return;}
 if(secretModsEnabled&&wingMod.installed){openAerodynamicWingsDangerConfirm('masterOff');return;}
 if(secretModsEnabled){continueSecretModRemoval();return;}
 secretModsEnabled=!secretModsEnabled;
 try{window.external.SetSecretModsEnabled(secretModsEnabled);}catch(e){}
 showSecretModFeedback(
  secretModsEnabled
   ?(gameRunning?'PATCH BAY ARMED — close Scrap Mechanic before changing secret mods.':'PATCH BAY ARMED — choose an individual secret mod to install it.')
   :'PATCH BAY OFFLINE — all installed secret mods are disabled.',
  secretModsEnabled?'good':'show');
 renderSecretModsState();
}
function continueSecretModRemoval(){
 if(secretTreeSaplingsInstalled){openTreeSaplingsDangerConfirm('masterOff');return;}
 if(secretNetworkStorageChestInstalled){openNetworkStorageChestDangerConfirm('masterOff');return;}
 if(secretWirelessVacuumPipeInstalled){openWirelessVacuumPipeDangerConfirm('masterOff');return;}
 if(secretRaidDetectorInstalled){openRaidDetectorDangerConfirm('masterOff');return;}
 if(secretBetterPlasmaDrillsInstalled){openPlasmaDangerConfirm('masterOff');return;}
 if(secretDualFluidCannonInstalled){openCannonDangerConfirm('masterOff');return;}
 disableAllSecretModsConfirmed();
}
function disableAllSecretModsConfirmed(){
 runGameplayModsBatch(false,function(success,data){
  if(!success){showGameplayBatchResult(data||{Success:false,Error:'Patch Bay removal stopped safely.'},false);return;}
  if(secretDeveloperCommandsInstalled){
   setDeveloperCommandsMod(false,secretDeveloperCommandsMode,function(commandsRemoved){
    if(commandsRemoved)finishDisableAllSecretMods();
   });
   return;
  }
  finishDisableAllSecretMods();
 },true);
 return true;
}
function finishDisableAllSecretMods(){
 secretModsEnabled=false;
 try{window.external.SetSecretModsEnabled(false);}catch(e){}
 showSecretModFeedback('PATCH BAY OFFLINE - all installed secret mods are disabled.','show');
 renderSecretModsState();
}
function stackSizeProfileReduces(){
 var values=String(secretStackSizeModifierInstalledMode||'').split(',');
 if(values.length!==4)return true;
 return stackSizeModifierSaved.blocks<parseInt(values[0],10)||stackSizeModifierSaved.interactives<parseInt(values[1],10)||stackSizeModifierSaved.parts<parseInt(values[2],10)||stackSizeModifierSaved.consumables<parseInt(values[3],10);
}
function toggleStackSizeModifierMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretStackSizeModifierInstalled){openStackSizeDanger('disable');return;}
 setStackSizeModifierMod(true);
}
function updateStackSizeModifierMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretStackSizeModifierNeedsUpdate)return;
 if(stackSizeProfileReduces()){openStackSizeDanger('update');return;}
 setStackSizeModifierMod(true);
}
function openStackSizeDanger(action){
 stackSizeDangerAction=action||'disable';
 var reducing=stackSizeDangerAction==='update';
 document.getElementById('stackSizeDangerTitle').innerText=reducing?'REDUCE STACK CAPACITY?':'DISABLE STACK SIZE MODIFIER?';
 document.getElementById('stackSizeDangerText').innerText=reducing?'The saved profile lowers at least one installed category. Existing slots may remain above the new item limit.':'Restoring vanilla stack limits can leave existing slots above their normal item limit.';
 var ack=document.getElementById('stackSizeDangerAck');ack.checked=false;
 document.getElementById('stackSizeDangerConfirm').disabled=true;
 document.getElementById('stackSizeDangerModal').className='hotfix-modal stack-discard-modal show';
 window.setTimeout(function(){document.getElementById('stackSizeDangerCancel').focus();},30);
}
function closeStackSizeDanger(){
 document.getElementById('stackSizeDangerModal').className='hotfix-modal stack-discard-modal';
 document.getElementById('stackSizeDangerAck').checked=false;stackSizeDangerAction='';
}
function stackSizeDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('stackSizeDangerModal'))closeStackSizeDanger();}
function updateStackSizeDangerConfirm(){document.getElementById('stackSizeDangerConfirm').disabled=!document.getElementById('stackSizeDangerAck').checked;}
function confirmStackSizeDanger(){
 if(!document.getElementById('stackSizeDangerAck').checked)return;
 var enable=stackSizeDangerAction==='update';closeStackSizeDanger();setStackSizeModifierMod(enable);
}
function setStackSizeModifierMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Stack Size Modifier.','bad');return false;}
 var updating=enabled&&secretStackSizeModifierInstalled&&secretStackSizeModifierNeedsUpdate;
 return runSingleGameModPatch('stack-size-modifier',enabled,'','stackSize',updating?'APPLYING NEW STACK PROFILE...':(enabled?'SCALING REGISTERED ITEM STACKS...':'RESTORING ORIGINAL STACK LIMITS...'),'Stack Size Modifier could not be changed.',function(data){
  secretStackSizeModifierInstalled=!!data.Installed;
  secretStackSizeModifierInstalledMode=String(data.Mode||'');
  showSecretModFeedback(secretStackSizeModifierInstalled?(updating?'STACK PROFILE UPDATED - category limits now match the saved configuration.':'STACK SIZE MODIFIER INSTALLED - Data, Survival, and ScrapLab item limits are active.'):'STACK SIZE MODIFIER REMOVED - original tags and limits were restored.','good');
 });
}
function toggleResourceLocatorMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 setResourceLocatorMod(secretResourceLocatorNeedsUpdate||!secretResourceLocatorInstalled);
}
function toggleRevivalBuffMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 setRevivalBuffMod(!secretRevivalBuffInstalled);
}
function toggleFullSpeedCarryingMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 setFullSpeedCarryingMod(!secretFullSpeedCarryingInstalled);
}
function toggleBetterEnginesMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 setBetterEnginesMod(!secretBetterEnginesInstalled);
}
function toggleBetterFreezerBeehiveMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 setBetterFreezerBeehiveMod(!secretBetterFreezerBeehiveInstalled);
}
function toggleBetterPlasmaDrillsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretBetterPlasmaDrillsInstalled){openPlasmaDangerConfirm('plasmaOnly');return;}
 setBetterPlasmaDrillsMod(true);
}
function toggleRaidDetectorMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretRaidDetectorNeedsUpdate){setRaidDetectorMod(true);return;}
 if(secretRaidDetectorInstalled){openRaidDetectorDangerConfirm('detectorOnly');return;}
 setRaidDetectorMod(true);
}
function toggleWirelessVacuumPipeMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretWirelessVacuumPipeNeedsUpdate){setWirelessVacuumPipeMod(true);return;}
 if(secretWirelessVacuumPipeInstalled){openWirelessVacuumPipeDangerConfirm('wirelessPipeOnly');return;}
 setWirelessVacuumPipeMod(true);
}
function toggleNetworkStorageChestMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretNetworkStorageChestInstalled){openNetworkStorageChestDangerConfirm('networkStorageOnly');return;}
 setNetworkStorageChestMod(true);
}
function updateNetworkStorageChestMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretNetworkStorageChestNeedsUpdate)return;
 setNetworkStorageChestMod(true);
}
function loadCatalogMod(mod,readStatus){
 var data=null;
 try{data=parseResult(readStatus());}catch(ignore){}
 mod.can=!!(data&&data.Success&&data.CanApply!==false);
 if(!data||!data.Success){
  mod.reason=(data&&data.Error)||'Could not read the '+mod.name+' state.';
  mod.compatibility='';
  showSecretModFeedback(mod.reason,'bad');
 }else{
  mod.installed=!!data.Installed;
  mod.update=!!data.NeedsUpdate;
  mod.paused=data.Mode==='paused';
  mod.compatibility=String(data.CompatibilityState||'');
  mod.reason=String(data.CompatibilityReason||'');
 }
 return mod.installed;
}
function renderCatalogMod(mod){
 var id=mod.id,btn=document.getElementById(id+'Switch'),row=document.getElementById(id+'Row');
 var update=document.getElementById(id+'Update'),state=document.getElementById(id+'State');
 if(!btn||!row||!state)return;
 var locked=!secretModsEnabled||!mod.can;
 btn.className=mod.installed?'secret-switch on':'secret-switch';
 btn.setAttribute('aria-checked',mod.installed?'true':'false');
 btn.disabled=locked||operationBusy||secretModBusy||!!gameRunning;
 if(update){update.style.display=mod.update?'block':'none';update.disabled=btn.disabled;}
 row.className='secret-mod-row secret-mod-card'+(mod.installed?' enabled':'')+(locked?' locked':'');
 var label=mod.update?patchUpdateLabel(mod.compatibility):compatibilityStateLabel(mod.installed,mod.compatibility);
 if(!mod.can&&!mod.compatibility)label='CHECK FAILED';
 if(mod===wingMod){
  var mode=document.getElementById('wingFlightMode');
  if(mode){
   mode.style.display=mod.installed&&!mod.update?'block':'none';
   mode.disabled=btn.disabled||!mod.installed||mod.update;
   mode.innerText=mod.paused?'RESUME':'PAUSE';
   mode.title=mod.paused?'Resume lift and drag':'Pause lift and drag. Keep all wing parts installed.';
   mode.setAttribute('aria-label',mode.title);
  }
  if(mod.installed&&!mod.update)label=mod.paused?'INSTALLED - FLIGHT PAUSED':'INSTALLED - FLIGHT ACTIVE';
 }
 state.innerText=secretModBusy&&secretModBusyTarget===id?'APPLYING...':(gameRunning?'GAME RUNNING - CLOSE IT FIRST':label);
 renderCompatibilityReason(id+'Reason',mod.installed,mod.can,mod.reason,!mod.can||mod.update||reapplyRequired(mod.compatibility));
}
function syncCatalogMod(mod,installed){
 mod.installed=installed;
 mod.update=false;
 if(!installed)mod.paused=false;
 mod.can=true;mod.reason='';mod.compatibility='';
}
function canPatchCatalogMod(mod){
 if(operationBusy||!secretModsEnabled||secretModBusy||!mod.can)return false;
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing '+mod.name+'.','bad');return false;}
 return true;
}
function togglePortableProductionMod(){
 if(!canPatchCatalogMod(portableMod))return;
 if(portableMod.installed&&!portableMod.update){openPortableProductionDangerConfirm('portableOnly');return;}
 setPortableProductionMod(true);
}
function updatePortableProductionMod(){if(portableMod.update)setPortableProductionMod(true);}
function setPortableProductionMod(enabled){
 if(!canPatchCatalogMod(portableMod))return false;
 var updating=enabled&&portableMod.installed&&portableMod.update;
 return runSingleGameModPatch(portableMod.key,enabled,'',portableMod.id,updating?'UPDATING PORTABLE MACHINES...':(enabled?'INSTALLING PORTABLE MACHINES...':'REMOVING PORTABLE MACHINES...'),'Could not change Portable Production.',function(data){
  if(updating&&portableMod.installed){showSecretModFeedback('PORTABLE PRODUCTION UPDATED'+(data.CompatibilityReason?' - '+data.CompatibilityReason:''),'good');return;}
  showSecretModFeedback(portableMod.installed?'PORTABLE PRODUCTION - Craft both machines after the Small Chest.':'PORTABLE PRODUCTION REMOVED','good');
 });
}
function toggleAerodynamicWingsMod(){
 if(!canPatchCatalogMod(wingMod))return;
 if(wingMod.installed&&!wingMod.update){openAerodynamicWingsDangerConfirm('wingsOnly');return;}
 setAerodynamicWingsMod(true);
}
function updateAerodynamicWingsMod(){if(wingMod.update)setAerodynamicWingsMod(true);}
function toggleWingFlight(){
 if(!wingMod.installed||wingMod.update)return;
 setAerodynamicWingsMod(true,wingMod.paused?'active':'paused');
}
function setAerodynamicWingsMod(enabled,mode){
 if(!canPatchCatalogMod(wingMod))return false;
 var updating=enabled&&wingMod.installed&&wingMod.update;
 var working=mode?(mode==='paused'?'PAUSING FLIGHT...':'RESUMING FLIGHT...'):(enabled?'INSTALLING WING PARTS...':'REMOVING WING PARTS...');
 return runSingleGameModPatch(wingMod.key,enabled,mode||'',wingMod.id,working,'Could not change Aerodynamic Wings.',function(data){
  wingMod.paused=data.Mode==='paused';
  if(updating&&wingMod.installed){showSecretModFeedback(wingMod.paused?'WINGS UPDATED - Flight remains paused. Check existing wing alignment.':'WINGS UPDATED - Check existing wing alignment. Mount new wings by their sides.','good');return;}
  showSecretModFeedback(!wingMod.installed?'AERODYNAMIC WINGS REMOVED':(wingMod.paused?'FLIGHT PAUSED - Wing parts and Craftbot recipes remain installed.':'FLIGHT ACTIVE - Find all 15 wings after Thruster Level 1 in the Craftbot.'),'good');
 });
}
function toggleBetterCraftingMod(){setBetterCraftingMod(craftingMod.update||!craftingMod.installed);}
function updateBetterCraftingMod(){if(craftingMod.update)setBetterCraftingMod(true);}
function setBetterCraftingMod(enabled){
 if(!canPatchCatalogMod(craftingMod))return false;
 return runSingleGameModPatch(craftingMod.key,enabled,'',craftingMod.id,enabled?'UPDATING CRAFTBOT RECIPES...':'RESTORING CRAFTBOT RECIPES...','Could not change Better Crafting.',function(){
  showSecretModFeedback(craftingMod.installed?'BETTER CRAFTING - 61 decoration updates and 4 Totebot recycling recipes.':'BETTER CRAFTING REMOVED - Original recipes restored.','good');
 });
}
function toggleTreeSaplingsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretTreeSaplingsNeedsUpdate){setTreeSaplingsMod(true);return;}
 if(secretTreeSaplingsInstalled){openTreeSaplingsDangerConfirm('treeSaplingsOnly');return;}
 setTreeSaplingsMod(true);
}
function updateTreeSaplingsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretTreeSaplingsNeedsUpdate)return;
 setTreeSaplingsMod(true);
}
function updateResourceLocatorMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretResourceLocatorNeedsUpdate)return;
 setResourceLocatorMod(true);
}
function updateRevivalBuffMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretRevivalBuffNeedsUpdate)return;
 setRevivalBuffMod(true);
}
function updateFullSpeedCarryingMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretFullSpeedCarryingNeedsUpdate)return;
 setFullSpeedCarryingMod(true);
}
function updateBetterEnginesMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretBetterEnginesNeedsUpdate)return;
 setBetterEnginesMod(true);
}
function updateBetterFreezerBeehiveMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretBetterFreezerBeehiveNeedsUpdate)return;
 setBetterFreezerBeehiveMod(true);
}
function updateDeveloperCommandsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretDeveloperCommandsNeedsUpdate)return;
 setDeveloperCommandsMod(true,secretDeveloperCommandsMode);
}
function updateChemicalFertilizerMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretChemicalFertilizerNeedsUpdate)return;
 setChemicalFertilizerMod(true);
}
function updateDualFluidCannonMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretDualFluidCannonNeedsUpdate)return;
 setDualFluidCannonMod(true);
}
function runSingleGameModPatch(action,enabled,mode,target,working,errorMessage,onSuccess,completed){
 secretModBusy=true;secretModBusyTarget=target;operationBusy=true;
 showSecretModFeedback(working,'working');
 renderSecretModsState();applyGameLock(gameRunning);
 return beginGamePatchOperation(action,enabled,mode||'',function(data){
  secretModBusy=false;secretModBusyTarget='';operationBusy=false;
  if(data.Cancelled){
   showSecretModFeedback('No changes were made because administrator permission was cancelled.','show');
   applyGameLock(gameRunning);renderSecretModsState();if(completed)completed(false,data);return;
  }
  if(!data.Success){
   showSecretModFeedback(data.Error||errorMessage,'bad');
   applyGameLock(gameRunning);renderSecretModsState();if(completed)completed(false,data);return;
  }
  if(data.BackupPath)lastGameBackupPath=data.BackupPath;
 if(action!==wingMod.key||!mode)applyGameplayModLocalState(action,!!data.Installed);
  onSuccess(data);
  applyGameLock(gameRunning);renderSecretModsState();
  if(completed)completed(true,data);
 },errorMessage);
}
function applyGameplayModLocalState(key,installed){
 var wingsChanged=key===wingMod.key&&(wingMod.installed!==installed||wingMod.update);
 var portableChanged=key===portableMod.key&&portableMod.installed!==installed;
 if(key==='resource-locator'){secretResourceLocatorInstalled=installed;secretResourceLocatorNeedsUpdate=false;}
 else if(key==='revival-buffs'){secretRevivalBuffInstalled=installed;secretRevivalBuffNeedsUpdate=false;}
 else if(key==='full-speed-carrying'){secretFullSpeedCarryingInstalled=installed;secretFullSpeedCarryingNeedsUpdate=false;}
 else if(key==='better-engines'){secretBetterEnginesInstalled=installed;secretBetterEnginesNeedsUpdate=false;}
 else if(key==='better-freezer-beehive'){secretBetterFreezerBeehiveInstalled=installed;secretBetterFreezerBeehiveNeedsUpdate=false;}
 else if(key==='better-plasma-drills'){secretBetterPlasmaDrillsInstalled=installed;secretBetterPlasmaDrillsNeedsUpdate=false;}
 else if(key==='raid-detector'){secretRaidDetectorInstalled=installed;secretRaidDetectorNeedsUpdate=false;}
 else if(key==='wireless-vacuum-pipe'){secretWirelessVacuumPipeInstalled=installed;secretWirelessVacuumPipeNeedsUpdate=false;}
 else if(key==='network-storage-chest'){secretNetworkStorageChestInstalled=installed;secretNetworkStorageChestNeedsUpdate=false;}
 else if(key==='tree-saplings'){secretTreeSaplingsInstalled=installed;secretTreeSaplingsNeedsUpdate=false;}
 else if(key===portableMod.key)syncCatalogMod(portableMod,installed);
 else if(key===wingMod.key)syncCatalogMod(wingMod,installed);
 else if(key===craftingMod.key)syncCatalogMod(craftingMod,installed);
 else if(key==='chemical-fertilizer'){secretChemicalFertilizerInstalled=installed;secretChemicalFertilizerNeedsUpdate=false;if(!installed){secretDualFluidCannonInstalled=false;secretDualFluidCannonNeedsUpdate=false;resetGameplayCompatibility('dual-fluid-cannon');}}
 else if(key==='dual-fluid-cannon'){secretDualFluidCannonInstalled=installed;secretDualFluidCannonNeedsUpdate=false;if(installed){secretChemicalFertilizerInstalled=true;secretChemicalFertilizerNeedsUpdate=false;resetGameplayCompatibility('chemical-fertilizer');}}
 else if(key==='developer-commands'){secretDeveloperCommandsInstalled=installed;secretDeveloperCommandsNeedsUpdate=false;}
 else if(key==='stack-size-modifier'){secretStackSizeModifierInstalled=installed;secretStackSizeModifierNeedsUpdate=false;}
 if(secretStackSizeModifierInstalled&&(wingsChanged||portableChanged)){
  secretStackSizeModifierNeedsUpdate=true;
  secretStackSizeModifierReason='The registered item catalog changed. Update Stack Size Modifier to refresh custom part entries.';
 }
 if(secretStackSizeModifierInstalled&&installed&&(key==='better-plasma-drills'||key==='raid-detector'||key==='tree-saplings'||key==='wireless-vacuum-pipe'||key==='network-storage-chest'))secretStackSizeModifierNeedsUpdate=true;
 resetGameplayCompatibility(key);
}
function resetGameplayCompatibility(key){
 if(key==='resource-locator'){secretResourceLocatorCompatibility='';secretResourceLocatorCanApply=true;secretResourceLocatorReason='';}
 else if(key==='revival-buffs'){secretRevivalBuffCompatibility='';secretRevivalBuffCanApply=true;secretRevivalBuffReason='';}
 else if(key==='full-speed-carrying'){secretFullSpeedCarryingCompatibility='';secretFullSpeedCarryingCanApply=true;secretFullSpeedCarryingReason='';}
 else if(key==='better-engines'){secretBetterEnginesCompatibility='';secretBetterEnginesCanApply=true;secretBetterEnginesReason='';}
 else if(key==='better-freezer-beehive'){secretBetterFreezerBeehiveCompatibility='';secretBetterFreezerBeehiveCanApply=true;secretBetterFreezerBeehiveReason='';}
 else if(key==='better-plasma-drills'){secretBetterPlasmaDrillsCompatibility='';secretBetterPlasmaDrillsCanApply=true;secretBetterPlasmaDrillsReason='';}
 else if(key==='raid-detector'){secretRaidDetectorCompatibility='';secretRaidDetectorCanApply=true;secretRaidDetectorReason='';}
 else if(key==='wireless-vacuum-pipe'){secretWirelessVacuumPipeCompatibility='';secretWirelessVacuumPipeCanApply=true;secretWirelessVacuumPipeReason='';}
 else if(key==='network-storage-chest'){secretNetworkStorageChestCompatibility='';secretNetworkStorageChestCanApply=true;secretNetworkStorageChestReason='';}
 else if(key==='tree-saplings'){secretTreeSaplingsCompatibility='';secretTreeSaplingsCanApply=true;secretTreeSaplingsReason='';}
 else if(key==='chemical-fertilizer'){secretChemicalFertilizerCompatibility='';secretChemicalFertilizerCanApply=true;secretChemicalFertilizerReason='';}
 else if(key==='dual-fluid-cannon'){secretDualFluidCannonCompatibility='';secretDualFluidCannonCanApply=true;secretDualFluidCannonReason='';secretDualFluidCannonError='';}
 else if(key==='developer-commands'){secretDeveloperCommandsCompatibility='';secretDeveloperCommandsCanApply=true;secretDeveloperCommandsReason='';secretDeveloperCommandsError='';}
 else if(key==='stack-size-modifier'){secretStackSizeModifierCompatibility='';secretStackSizeModifierCanApply=true;secretStackSizeModifierReason='';}
}
function applyGameplayBatchState(data){
 var items=data&&data.BatchItems?data.BatchItems:[];
 for(var i=0;i<items.length;i++){
  var item=items[i]||{},outcome=String(item.Outcome||'');
  if(outcome==='INSTALLED'||outcome==='UPDATED'||outcome==='ALREADY ACTIVE')applyGameplayModLocalState(String(item.Key||''),true);
  else if(outcome==='REMOVED')applyGameplayModLocalState(String(item.Key||''),false);
 }
}
function setNetworkStorageChestMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Network Storage Chest.','bad');return false;}
 var wasNetworkStorageUpdate=enabled&&secretNetworkStorageChestInstalled&&secretNetworkStorageChestNeedsUpdate;
 return runSingleGameModPatch('network-storage-chest',enabled,'','networkStorage',wasNetworkStorageUpdate?'UPDATING NETWORK STORAGE CHEST...':enabled?'BUILDING NETWORK STORAGE TERMINAL...':'REMOVING NETWORK STORAGE CHEST REGISTRATIONS...','Network Storage Chest could not be changed.',function(data){
  secretNetworkStorageChestInstalled=!!data.Installed;
  showSecretModFeedback(wasNetworkStorageUpdate?'NETWORK STORAGE UPDATED - The original chest and storage controls are ready.':secretNetworkStorageChestInstalled?'NETWORK STORAGE CHEST INSTALLED - local catalog, selectable routing, and optional wireless access are ready.':'NETWORK STORAGE CHEST REMOVED - registrations, recipe, runtime, languages, and icon were restored.','good');
 });
}
function setTreeSaplingsMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Tree Saplings.','bad');return false;}
 var wasSaplingsUpdate=enabled&&secretTreeSaplingsInstalled&&secretTreeSaplingsNeedsUpdate;
 return runSingleGameModPatch('tree-saplings',enabled,'','treeSaplings',enabled?(wasSaplingsUpdate?'UPDATING TREE SAPLINGS...':'PLANTING TREE SAPLINGS PATCH...'):'REMOVING TREE SAPLINGS REGISTRATIONS...','Tree Saplings could not be changed.',function(data){
  secretTreeSaplingsInstalled=!!data.Installed;
  showSecretModFeedback(secretTreeSaplingsInstalled?(wasSaplingsUpdate?'TREE SAPLINGS UPDATED - Deliver packed tomato crates to the Hideout to buy saplings.':'TREE SAPLINGS INSTALLED - Four species, planting and tomato crate trades are ready.'):'TREE SAPLINGS REMOVED - sapling registrations and owned files were restored; grown native trees remain safe.','good');
 });
}
function setWirelessVacuumPipeMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Wireless Vacuum Pipe.','bad');return false;}
 var wasWirelessUpdate=enabled&&secretWirelessVacuumPipeInstalled&&secretWirelessVacuumPipeNeedsUpdate;
 return runSingleGameModPatch('wireless-vacuum-pipe',enabled,'','wirelessPipe',wasWirelessUpdate?'UPDATING WIRELESS VACUUM PIPE...':(enabled?'LINKING WIRELESS VACUUM PIPE NETWORKS...':'REMOVING WIRELESS VACUUM PIPE REGISTRATIONS...'),'Wireless Vacuum Pipe could not be changed.',function(data){
  secretWirelessVacuumPipeInstalled=!!data.Installed;
  showSecretModFeedback(secretWirelessVacuumPipeInstalled?(wasWirelessUpdate?'WIRELESS VACUUM PIPE UPDATED - Open a Link in game to change Auto Send. Existing links default to on.':'WIRELESS VACUUM PIPE INSTALLED - Link and Send/Receive channels are ready across worlds.'):'WIRELESS VACUUM PIPE REMOVED - its runtime, recipe, registrations, languages, and icon entry were restored.','good');
 });
}
function updateWirelessVacuumPipeMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretWirelessVacuumPipeNeedsUpdate)return;
 setWirelessVacuumPipeMod(true);
}
function updateRaidDetectorMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretRaidDetectorNeedsUpdate)return;
 setRaidDetectorMod(true);
}
function setRaidDetectorMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Raid Detector.','bad');return false;}
 var wasDetectorUpdate=enabled&&secretRaidDetectorInstalled&&secretRaidDetectorNeedsUpdate;
 return runSingleGameModPatch('raid-detector',enabled,'','detector',wasDetectorUpdate?'UPDATING RAID DETECTOR...':(enabled?'CALIBRATING RAID DETECTOR...':'REMOVING RAID DETECTOR REGISTRATIONS...'),'Raid Detector could not be changed.',function(data){
  secretRaidDetectorInstalled=!!data.Installed;
  showSecretModFeedback(wasDetectorUpdate?'RAID DETECTOR UPDATED - Check attachments on the old upper three rows.':(secretRaidDetectorInstalled?'RAID DETECTOR INSTALLED - the trader part and 256-meter logic sensor are ready.':'RAID DETECTOR REMOVED - its registrations, script, trade, and icon were restored.'),'good');
 });
}
function updateBetterPlasmaDrillsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy||!secretBetterPlasmaDrillsNeedsUpdate)return;
 setBetterPlasmaDrillsMod(true);
}
function setBetterFreezerBeehiveMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Better Freezer & Beehive.','bad');
  return false;
 }
 return runSingleGameModPatch('better-freezer-beehive',enabled,'','freezerBeehive',enabled?'UPGRADING FREEZER & BEEHIVE PRODUCTION...':'RESTORING ORIGINAL FREEZER & BEEHIVE...','Better Freezer & Beehive could not be changed.',function(data){
  secretBetterFreezerBeehiveInstalled=!!data.Installed;
  showSecretModFeedback(secretBetterFreezerBeehiveInstalled?'BETTER FREEZER & BEEHIVE INSTALLED - water automation, five-slot new machines, and 4x production are ready.':'BETTER FREEZER & BEEHIVE REMOVED - vanilla scripts restored; existing five-slot containers remain safe.','good');
 });
}
function setBetterPlasmaDrillsMod(enabled){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before changing Better Plasma Drills.','bad');return false;}
 var wasPlasmaUpdate=enabled&&secretBetterPlasmaDrillsInstalled&&secretBetterPlasmaDrillsNeedsUpdate;
 return runSingleGameModPatch('better-plasma-drills',enabled,'','plasma',wasPlasmaUpdate?'UPDATING BETTER PLASMA DRILLS...':(enabled?'FORGING ADVANCED PLASMA DRILLS...':'REMOVING ADVANCED PLASMA DRILLS...'),'Better Plasma Drills could not be changed.',function(data){
  secretBetterPlasmaDrillsInstalled=!!data.Installed;
  showSecretModFeedback(secretBetterPlasmaDrillsInstalled?(wasPlasmaUpdate?'BETTER PLASMA DRILLS UPDATED - The level 4 and 5 upgrades and damage scaling are ready.':'BETTER PLASMA DRILLS INSTALLED - levels 4 and 5 and increased unit damage are ready.'):'BETTER PLASMA DRILLS REMOVED - the original three-level chain was restored.','good');
 });
}
function setBetterEnginesMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Better Engines.','bad');
  return false;
 }
 return runSingleGameModPatch('better-engines',enabled,'','engines',enabled?'TUNING BETTER ENGINES...':'RESTORING ORIGINAL ENGINES...','Better Engines could not be changed.',function(data){
  secretBetterEnginesInstalled=!!data.Installed;
  showSecretModFeedback(secretBetterEnginesInstalled?'BETTER ENGINES INSTALLED - Electric power and level-5 Electric/Gas efficiency increased.':'BETTER ENGINES REMOVED - the original engine tables were restored.','good');
 });
}
function setFullSpeedCarryingMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Full-Speed Carrying.','bad');
  return false;
 }
 return runSingleGameModPatch('full-speed-carrying',enabled,'','carrying',enabled?'PREPARING FULL-SPEED CARRYING...':'REMOVING FULL-SPEED CARRYING...','Full-Speed Carrying could not be changed.',function(data){
  secretFullSpeedCarryingInstalled=!!data.Installed;
  showSecretModFeedback(secretFullSpeedCarryingInstalled?'FULL-SPEED CARRYING INSTALLED - hand-carried objects and Lift-held creations now allow sprinting.':'FULL-SPEED CARRYING REMOVED - the original carry restrictions were restored.','good');
 });
}
function setRevivalBuffMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Revival Buff Recovery.','bad');
  return false;
 }
 return runSingleGameModPatch('revival-buffs',enabled,'','revival',enabled?'PREPARING REVIVAL BUFF RECOVERY...':'REMOVING REVIVAL BUFF RECOVERY...','Revival Buff Recovery could not be changed.',function(data){
  secretRevivalBuffInstalled=!!data.Installed;
  showSecretModFeedback(secretRevivalBuffInstalled?'REVIVAL BUFF RECOVERY INSTALLED - Revival Baguettes now restore all pizza and veggie-burger buffs held at knockout.':'REVIVAL BUFF RECOVERY REMOVED - normal SurvivalPlayer behavior was restored.','good');
 });
}
function setResourceLocatorMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Resource Locator Dots.','bad');
  return false;
 }
 return runSingleGameModPatch('resource-locator',enabled,'','resource',enabled?'PREPARING RESOURCE LOCATOR DOTS INSTALLATION...':'PREPARING RESOURCE LOCATOR DOTS REMOVAL...','Resource Locator Dots could not be changed.',function(data){
  secretResourceLocatorInstalled=!!data.Installed;
  secretResourceLocatorNeedsUpdate=!!data.NeedsUpdate;
  showSecretModFeedback(secretResourceLocatorInstalled?'RESOURCE LOCATOR DOTS INSTALLED — equip the Connect Tool to reveal nearby resource cores. The locator output stays inactive.':'RESOURCE LOCATOR DOTS REMOVED — the verified original HarvestCore script was restored.','good');
 });
}
function toggleDeveloperCommandsMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretDeveloperCommandsInstalled){setDeveloperCommandsMod(false);return;}
 openDeveloperCommandOptions();
}
function tryCommandUpgrade(){
 if(!commandUpgradePending||gameRunning!==false||operationBusy||secretModBusy||
    tutorialActive||updateInstallBusy||pendingGamePatchOperation)return;
 if(!secretDeveloperCommandsInstalled||!secretDeveloperCommandsNeedsUpdate||!secretModsEnabled)return;
 var options=document.getElementById('developerCommandModal');
 if(options&&options.className.indexOf(' show')>=0)return;
 // One elevated request per launch. Cancel leaves the manual Update button available.
 commandUpgradePending=false;
 showUpdateToast('DEVELOPER COMMANDS','Updating command access to keep Survival quests and starter items unchanged. Windows may ask for approval.','',12000);
 setDeveloperCommandsMod(true,'upgrade',function(ok,data){
  if(ok)showUpdateToast('DEVELOPER COMMANDS UPDATED',(secretDeveloperCommandsMode==='everyone'?'Every Player':'Host Only')+' kept. Quests and starting items use normal Survival rules.','good',8000);
  else showUpdateToast('COMMAND UPDATE PENDING',data&&data.Error?data.Error:'Use Update in Patch Bay before playing. The old command patch can skip quests.','bad',12000);
 });
}
function setDeveloperCommandsMod(enabled,mode,completed){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Developer Commands.','bad');
  return false;
 }
 commandUpgradePending=false;
 var selectedMode=mode==='upgrade'?'upgrade':(mode==='everyone'?'everyone':'host');
 return runSingleGameModPatch('developer-commands',enabled,selectedMode,'commands',enabled?'PREPARING DEVELOPER COMMAND ACCESS...':'PREPARING DEVELOPER COMMANDS REMOVAL...','Developer Commands could not be changed.',function(data){
  secretDeveloperCommandsInstalled=!!data.Installed;
  secretDeveloperCommandsMode=data.Mode==='everyone'?'everyone':(data.Mode==='host'?'host':secretDeveloperCommandsMode);
  secretDeveloperCommandsError='';
  showSecretModFeedback(secretDeveloperCommandsInstalled?(secretDeveloperCommandsMode==='everyone'?'DEVELOPER COMMANDS READY FOR EVERY PLAYER - guests need the updated command patch. Try /fly or /spawntree in chat.':'DEVELOPER COMMANDS READY FOR HOST ONLY - try /fly, /growalltree, or /unlimited in chat.'):'DEVELOPER COMMANDS REMOVED - the original SurvivalGame script was restored.','good');
 },completed);
}
function openDeveloperCommandOptions(){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Developer Command options.','bad');
  return;
 }
 developerCommandDraftMode=secretDeveloperCommandsMode||'host';
 document.getElementById('developerEveryoneAck').checked=false;
 renderDeveloperCommandOptions();
 document.getElementById('developerCommandModal').className='hotfix-modal developer-command-modal show';
 window.setTimeout(function(){document.getElementById(developerCommandDraftMode==='everyone'?'developerModeEveryone':'developerModeHost').focus();},30);
}
function closeDeveloperCommandConfirm(){
 document.getElementById('developerCommandModal').className='hotfix-modal developer-command-modal';
 document.getElementById('developerEveryoneAck').checked=false;
}
function developerCommandBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('developerCommandModal'))closeDeveloperCommandConfirm();
}
function selectDeveloperCommandMode(mode){
 developerCommandDraftMode=mode==='everyone'?'everyone':'host';
 document.getElementById('developerEveryoneAck').checked=false;
 renderDeveloperCommandOptions();
}
function renderDeveloperCommandOptions(){
 var everyone=developerCommandDraftMode==='everyone';
 document.getElementById('developerModeHost').className='command-access-option'+(!everyone?' selected':'');
 document.getElementById('developerModeEveryone').className='command-access-option'+(everyone?' selected':'');
 document.getElementById('developerEveryoneWarning').className=everyone?'command-everyone-warning show':'command-everyone-warning';
 var button=document.getElementById('developerCommandConfirmButton');
 var unchanged=secretDeveloperCommandsInstalled&&secretDeveloperCommandsMode===developerCommandDraftMode;
 button.innerHTML='<span>!</span>'+(secretDeveloperCommandsInstalled?'APPLY ACCESS MODE':(everyone?'INSTALL FOR EVERY PLAYER':'INSTALL HOST ONLY'));
 button.disabled=unchanged||(everyone&&!document.getElementById('developerEveryoneAck').checked);
 document.getElementById('developerCommandFootNote').innerText=unchanged
  ?'This access mode is already installed.'
  :(everyone?'Guests need the updated command patch to receive command access.':'Only the world host will receive command access.');
}
function updateDeveloperCommandOptionButton(){
 renderDeveloperCommandOptions();
}
function applyDeveloperCommandOptions(){
 if(document.getElementById('developerCommandConfirmButton').disabled)return;
 var mode=developerCommandDraftMode;
 closeDeveloperCommandConfirm();
 setDeveloperCommandsMod(true,mode);
}
function defaultStackSizeModifierSettings(){
 return {globalPreset:1,blocks:1,interactives:1,parts:1,consumables:1};
}
function cloneStackSizeModifierSettings(value){
 value=value||defaultStackSizeModifierSettings();
 return {globalPreset:Number(value.globalPreset)||1,blocks:Number(value.blocks)||1,interactives:Number(value.interactives)||1,parts:Number(value.parts)||1,consumables:Number(value.consumables)||1};
}
function clampStackSizeMultiplier(value){
 value=parseInt(value,10);
 if(isNaN(value))value=1;
 return Math.max(1,Math.min(20,value));
}
function normalizeStackSizeModifierSettings(value){
 value=value||{};
 return {
  globalPreset:clampStackSizeMultiplier(value.GlobalPreset||value.globalPreset),
  blocks:clampStackSizeMultiplier(value.Blocks||value.blocks),
  interactives:clampStackSizeMultiplier(value.Interactives||value.interactives),
  parts:clampStackSizeMultiplier(value.Parts||value.parts),
  consumables:clampStackSizeMultiplier(value.Consumables||value.consumables)
 };
}
function stackSizeModifierSettingsEqual(left,right){
 return !!left&&!!right&&left.globalPreset===right.globalPreset&&left.blocks===right.blocks&&left.interactives===right.interactives&&left.parts===right.parts&&left.consumables===right.consumables;
}
function stackSizeModifierDirty(){return !stackSizeModifierSettingsEqual(stackSizeModifierDraft,stackSizeModifierSaved);}
function loadStackSizeModifierOptions(){
 var data;
 try{data=parseResult(window.external.GetStackSizeModifierOptions());}
 catch(e){data={Success:false,Error:e.message};}
 if(data&&data.Success!==false&&data.Settings){
  stackSizeModifierSaved=normalizeStackSizeModifierSettings(data.Settings);
  stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeModifierSaved);
  stackSizeModifierWarning=String(data.Warning||'');
 }else{
  stackSizeModifierSaved=defaultStackSizeModifierSettings();
  stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeModifierSaved);
  stackSizeModifierWarning=String(data&&data.Error||'Stack settings could not be loaded. Safe 1x defaults are active.');
 }
 stackSizeModifierLoaded=true;
 renderStackSizeModifierOptions();
 renderSecretModsState();
}
function openStackSizeModifierOptions(){
 if(!stackSizeModifierLoaded)loadStackSizeModifierOptions();
 stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeModifierSaved);
 stackSizeModifierCloseApp=false;
 stackSizeInputSnapshot=null;
 closeStackSizeDiscardConfirm();
 renderStackSizeModifierOptions();
 document.getElementById('stackSizeModifierModal').className='hotfix-modal stack-size-modal show';
 window.setTimeout(function(){var input=document.getElementById('stackGlobalInput');if(input){input.focus();input.select();}},35);
}
function isStackSizeModifierOpen(){
 var modal=document.getElementById('stackSizeModifierModal');
 var discard=document.getElementById('stackSizeDiscardModal');
 return !!((modal&&modal.className.indexOf(' show')>=0)||(discard&&discard.className.indexOf(' show')>=0));
}
function forceCloseStackSizeModifierOptions(){
 document.getElementById('stackSizeModifierModal').className='hotfix-modal stack-size-modal';
 document.getElementById('stackSizeDiscardModal').className='hotfix-modal stack-discard-modal';
 scheduleMachineryScrollbars();
}
function requestCloseStackSizeModifierOptions(closeApp){
 commitActiveStackSizeInput();
 stackSizeModifierCloseApp=!!closeApp;
 if(stackSizeModifierDirty()){
  document.getElementById('stackSizeDiscardModal').className='hotfix-modal stack-discard-modal show';
  window.setTimeout(function(){var button=document.getElementById('stackSizeDiscardKeep');if(button)button.focus();},30);
  return;
 }
 forceCloseStackSizeModifierOptions();
 if(stackSizeModifierCloseApp){stackSizeModifierCloseApp=false;window.external.CloseWindow();}
}
function stackSizeModifierBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('stackSizeModifierModal'))requestCloseStackSizeModifierOptions(false);
}
function closeStackSizeDiscardConfirm(){
 var modal=document.getElementById('stackSizeDiscardModal');
 if(modal)modal.className='hotfix-modal stack-discard-modal';
 stackSizeModifierCloseApp=false;
}
function stackSizeDiscardBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('stackSizeDiscardModal'))closeStackSizeDiscardConfirm();
}
function discardStackSizeModifierChanges(){
 var closeApp=stackSizeModifierCloseApp;
 stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeModifierSaved);
 stackSizeModifierCloseApp=false;
 forceCloseStackSizeModifierOptions();
 if(closeApp)window.external.CloseWindow();
}
function blockWindowCloseForStackSizeOptions(){
 if(!isStackSizeModifierOpen())return false;
 commitActiveStackSizeInput();
 if(!stackSizeModifierDirty())return false;
 stackSizeModifierCloseApp=true;
 document.getElementById('stackSizeDiscardModal').className='hotfix-modal stack-discard-modal show';
 return true;
}
function stackSizeInputId(key){
 return 'stack'+(key==='global'?'Global':(key==='blocks'?'Blocks':(key==='interactives'?'Interactives':(key==='parts'?'Parts':'Consumables'))))+'Input';
}
function stackSizeShellId(key){
 return 'stack'+(key==='global'?'Global':(key==='blocks'?'Blocks':(key==='interactives'?'Interactives':(key==='parts'?'Parts':'Consumables'))))+'Shell';
}
function stackSizeButtonId(key,suffix){
 return 'stack'+(key==='global'?'Global':(key==='blocks'?'Blocks':(key==='interactives'?'Interactives':(key==='parts'?'Parts':'Consumables'))))+suffix;
}
function commitActiveStackSizeInput(){
 var active=document.activeElement;
 if(!active)return;
 var keys=['global','blocks','interactives','parts','consumables'];
 for(var i=0;i<keys.length;i++)if(active.id===stackSizeInputId(keys[i])){commitStackSizeInput(keys[i]);return;}
}
function beginStackSizeInput(key){
 var input=document.getElementById(stackSizeInputId(key));
 stackSizeInputSnapshot=cloneStackSizeModifierSettings(stackSizeModifierDraft);
 if(input)input.setAttribute('data-start',String(key==='global'?stackSizeModifierDraft.globalPreset:stackSizeModifierDraft[key]));
}
function filterStackSizeInput(input){
 if(!input)return;
 var clean=String(input.value||'').replace(/[^0-9]/g,'');
 if(clean.length>2)clean=clean.substring(0,2);
 if(input.value!==clean)input.value=clean;
}
function commitStackSizeInput(key){
 var input=document.getElementById(stackSizeInputId(key));
 if(!input)return;
 var fallback=input.getAttribute('data-start')||String(key==='global'?stackSizeModifierDraft.globalPreset:stackSizeModifierDraft[key]);
 setStackSizeMultiplierDraft(key,clampStackSizeMultiplier(input.value||fallback));
 stackSizeInputSnapshot=null;
}
function stackSizeInputKey(e,key){
 e=e||window.event;
 var code=e.keyCode||e.which;
 var input=e.target||e.srcElement;
 if(code===13){if(input&&input.blur)input.blur();if(e.preventDefault)e.preventDefault();e.cancelBubble=true;return false;}
 if(code===27){
  if(stackSizeInputSnapshot)stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeInputSnapshot);
  renderStackSizeModifierOptions();
  if(input)input.value=String(key==='global'?stackSizeModifierDraft.globalPreset:stackSizeModifierDraft[key]);
  stackSizeInputSnapshot=cloneStackSizeModifierSettings(stackSizeModifierDraft);
  if(e.preventDefault)e.preventDefault();e.cancelBubble=true;return false;
 }
 if(code===38||code===40){adjustStackSizeMultiplier(key,code===38?1:-1);if(e.preventDefault)e.preventDefault();e.cancelBubble=true;return false;}
 return true;
}
function setStackSizeMultiplierDraft(key,value){
 value=clampStackSizeMultiplier(value);
 if(key==='global'){
  stackSizeModifierDraft.globalPreset=value;
  stackSizeModifierDraft.blocks=value;
  stackSizeModifierDraft.interactives=value;
  stackSizeModifierDraft.parts=value;
  stackSizeModifierDraft.consumables=value;
 }else stackSizeModifierDraft[key]=value;
 renderStackSizeModifierOptions(key);
}
function adjustStackSizeMultiplier(key,amount){
 var value=key==='global'?stackSizeModifierDraft.globalPreset:stackSizeModifierDraft[key];
 setStackSizeMultiplierDraft(key,Number(value)+Number(amount));
}
function resetStackSizeModifierOptions(){
 stackSizeModifierDraft=defaultStackSizeModifierSettings();
 renderStackSizeModifierOptions('global');
}
function pulseStackSizeControl(key){
 var shell=document.getElementById(stackSizeShellId(key));
 if(!shell)return;
 shell.className='stack-value-shell';
 var ignored=shell.offsetWidth;
 shell.className='stack-value-shell pulse';
 window.setTimeout(function(){if(shell) shell.className='stack-value-shell';},270);
}
function renderStackSizeModifierOptions(changedKey){
 var keys=['global','blocks','interactives','parts','consumables'];
 for(var i=0;i<keys.length;i++){
  var key=keys[i],value=key==='global'?stackSizeModifierDraft.globalPreset:stackSizeModifierDraft[key];
  var input=document.getElementById(stackSizeInputId(key));
  var minus=document.getElementById(stackSizeButtonId(key,'Minus'));
  var plus=document.getElementById(stackSizeButtonId(key,'Plus'));
  if(input&&document.activeElement!==input)input.value=String(value);
  if(minus)minus.disabled=value<=1;
  if(plus)plus.disabled=value>=20;
 }
 var custom=stackSizeModifierDraft.blocks!==stackSizeModifierDraft.globalPreset||stackSizeModifierDraft.interactives!==stackSizeModifierDraft.globalPreset||stackSizeModifierDraft.parts!==stackSizeModifierDraft.globalPreset||stackSizeModifierDraft.consumables!==stackSizeModifierDraft.globalPreset;
 var mix=document.getElementById('stackSizeMixIndicator');
 if(mix)mix.className=custom?'stack-size-mix show':'stack-size-mix';
 var dirty=stackSizeModifierDirty();
 var save=document.getElementById('stackSizeModifierSave');
 if(save)save.disabled=!dirty;
 var foot=document.getElementById('stackSizeModifierFootNote');
 if(foot)foot.innerText=dirty?'UNSAVED CHANGES — save or cancel this profile.':'Values are stored locally in ScrapLab.';
 var status=document.getElementById('stackSizeModifierStatus');
 if(status){
  status.className=stackSizeModifierWarning?'stack-size-status bad':'stack-size-status';
  status.innerText=stackSizeModifierWarning||(secretStackSizeModifierInstalled?'Save changes here, then use UPDATE on the Patch Catalog card.':'The saved profile will be used when the mod is installed.');
 }
 if(changedKey){
  pulseStackSizeControl(changedKey);
  if(changedKey==='global'){pulseStackSizeControl('blocks');pulseStackSizeControl('interactives');pulseStackSizeControl('parts');pulseStackSizeControl('consumables');}
 }
}
function saveStackSizeModifierOptions(){
 if(!stackSizeModifierDirty())return;
 var status=document.getElementById('stackSizeModifierStatus');
 if(status){status.className='stack-size-status';status.innerText='Saving the local multiplier profile...';}
 var data;
 try{
  data=parseResult(window.external.SaveStackSizeModifierOptions(
   stackSizeModifierDraft.globalPreset,
   stackSizeModifierDraft.blocks,
   stackSizeModifierDraft.interactives,
   stackSizeModifierDraft.parts,
   stackSizeModifierDraft.consumables));
 }catch(e){data={Success:false,Error:e.message};}
 if(!data||data.Success===false){
  if(status){status.className='stack-size-status bad';status.innerText=String(data&&data.Error||'The local configuration could not be saved.');}
  return;
 }
 stackSizeModifierSaved=normalizeStackSizeModifierSettings(data.Settings||stackSizeModifierDraft);
 stackSizeModifierDraft=cloneStackSizeModifierSettings(stackSizeModifierSaved);
 stackSizeModifierWarning=String(data.Warning||'');
 if(secretStackSizeModifierInstalled)secretStackSizeModifierNeedsUpdate=true;
 renderStackSizeModifierOptions();
 renderSecretModsState();
 forceCloseStackSizeModifierOptions();
 showSecretModFeedback(secretStackSizeModifierInstalled?'STACK SIZE PROFILE SAVED — use UPDATE to apply it to Scrap Mechanic.':'STACK SIZE PROFILE SAVED — install the mod when ready.','good');
}
function toggleChemicalFertilizerMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(secretChemicalFertilizerInstalled&&secretDualFluidCannonInstalled){
  openCannonDangerConfirm('removeBoth');
  return;
 }
 setChemicalFertilizerMod(!secretChemicalFertilizerInstalled);
}
function setChemicalFertilizerMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Chemical Fertilizer Splash.','bad');
  return false;
 }
 return runSingleGameModPatch('chemical-fertilizer',enabled,'','chemical',enabled?'PREPARING CHEMICAL FERTILIZER SPLASH INSTALLATION...':'PREPARING CHEMICAL FERTILIZER SPLASH REMOVAL...','Chemical Fertilizer Splash could not be changed.',function(data){
  secretChemicalFertilizerInstalled=!!data.Installed;
  if(!secretChemicalFertilizerInstalled)secretDualFluidCannonInstalled=false;
  showSecretModFeedback(secretChemicalFertilizerInstalled?'CHEMICAL FERTILIZER SPLASH INSTALLED - chemical hits fertilize directly; red Farmbot pesticide fertilizes a 2.5-block radius.':'CHEMICAL FERTILIZER SPLASH REMOVED - verified prior scripts were restored without removing other ScrapLab fixes.','good');
 });
}
function toggleDualFluidCannonMod(){
 if(operationBusy||!secretModsEnabled||secretModBusy)return;
 if(!secretDualFluidCannonInstalled&&!secretChemicalFertilizerInstalled){
  openDependencyConfirm('installBoth');
  return;
 }
 if(secretDualFluidCannonInstalled){openCannonDangerConfirm('cannonOnly');return;}
 setDualFluidCannonMod(true);
}
function setDualFluidCannonMod(enabled){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing Dual-Fluid Water Cannon.','bad');
  return false;
 }
 return runSingleGameModPatch('dual-fluid-cannon',enabled,'','cannon',enabled?'PREPARING DUAL-FLUID WATER CANNON INSTALLATION...':'PREPARING DUAL-FLUID WATER CANNON REMOVAL...','Dual-Fluid Water Cannon could not be changed.',function(data){
  secretDualFluidCannonInstalled=!!data.Installed;
  secretDualFluidCannonError='';
  if(secretDualFluidCannonInstalled)secretChemicalFertilizerInstalled=true;
  showSecretModFeedback(secretDualFluidCannonInstalled?'DUAL-FLUID WATER CANNON INSTALLED - connect logic, water, and chemical; each pulse fires every available liquid.':'DUAL-FLUID WATER CANNON REMOVED - Chemical Fertilizer Splash remains installed.','good');
 });
}
function openDependencyConfirm(action){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before changing linked secret mods.','bad');
  return;
 }
 secretDependencyAction=action;
 var install=action==='installBoth';
 document.getElementById('dependencyTitle').innerText=install?'INSTALL REQUIRED DEPENDENCY':'REMOVE LINKED DEPENDENCY';
 document.getElementById('dependencyKicker').innerText=install?'DUAL-FLUID WATER CANNON STARTUP':'CHEMICAL FERTILIZER SPLASH SHUTDOWN';
 document.getElementById('dependencyIntro').innerText=install
  ?'Dual-Fluid Water Cannon requires Chemical Fertilizer Splash. ScrapLab will install both in one protected operation.'
  :'Dual-Fluid Water Cannon depends on Chemical Fertilizer Splash. ScrapLab must remove the cannon patch first.';
 document.getElementById('dependencyFirstChange').innerText=install
  ?'Install Chemical Fertilizer Splash and verify all four game scripts.'
  :'Remove Dual-Fluid Water Cannon and restore the original cannon script.';
 document.getElementById('dependencySecondChange').innerText=install
  ?'Install Dual-Fluid Water Cannon after its dependency is verified.'
  :'Remove Chemical Fertilizer Splash only after the cannon is safely restored.';
 var button=document.getElementById('dependencyConfirmButton');
 button.innerHTML='<span>!</span>'+(install?'INSTALL FERTILIZER + DUAL-FLUID CANNON':'REMOVE CANNON + FERTILIZER');
 document.getElementById('dependencyModal').className='hotfix-modal dependency-modal show';
 window.setTimeout(function(){button.focus();},30);
}
function closeDependencyConfirm(){
 document.getElementById('dependencyModal').className='hotfix-modal dependency-modal';
 secretDependencyAction='';
}
function dependencyBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('dependencyModal'))closeDependencyConfirm();
}
function confirmDependencyChange(){
 var action=secretDependencyAction;
 closeDependencyConfirm();
 if(action==='installBoth')setDualFluidCannonMod(true);
 else if(action==='removeBoth')openCannonDangerConfirm('removeBoth');
}
function openAerodynamicWingsDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Aerodynamic Wings.','bad');return;}
 secretAerodynamicWingsDangerAction=action;
 var ack=document.getElementById('aerodynamicWingsDangerAck');ack.checked=false;
 document.getElementById('aerodynamicWingsDangerConfirmButton').disabled=true;
 document.getElementById('aerodynamicWingsDangerModal').className='hotfix-modal cannon-danger-modal show';
}
function updateAerodynamicWingsDangerConfirm(){document.getElementById('aerodynamicWingsDangerConfirmButton').disabled=!document.getElementById('aerodynamicWingsDangerAck').checked;}
function closeAerodynamicWingsDangerConfirm(){document.getElementById('aerodynamicWingsDangerModal').className='hotfix-modal cannon-danger-modal';document.getElementById('aerodynamicWingsDangerAck').checked=false;secretAerodynamicWingsDangerAction='';}
function aerodynamicWingsDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('aerodynamicWingsDangerModal'))closeAerodynamicWingsDangerConfirm();}
function confirmAerodynamicWingsDangerChange(){
 if(!document.getElementById('aerodynamicWingsDangerAck').checked)return;
 var action=secretAerodynamicWingsDangerAction;closeAerodynamicWingsDangerConfirm();
 if(action==='masterOff')continueSecretModRemoval();
 else setAerodynamicWingsMod(false);
}
function openPortableProductionDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Portable Production.','bad');return;}
 secretPortableProductionDangerAction=action;
 var ack=document.getElementById('portableProductionDangerAck');ack.checked=false;
 document.getElementById('portableProductionDangerConfirmButton').disabled=true;
 document.getElementById('portableProductionDangerModal').className='hotfix-modal cannon-danger-modal show';
}
function updatePortableProductionDangerConfirm(){document.getElementById('portableProductionDangerConfirmButton').disabled=!document.getElementById('portableProductionDangerAck').checked;}
function closePortableProductionDangerConfirm(){document.getElementById('portableProductionDangerModal').className='hotfix-modal cannon-danger-modal';document.getElementById('portableProductionDangerAck').checked=false;secretPortableProductionDangerAction='';}
function portableProductionDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('portableProductionDangerModal'))closePortableProductionDangerConfirm();}
function confirmPortableProductionDangerChange(){
 if(!document.getElementById('portableProductionDangerAck').checked)return;
 var action=secretPortableProductionDangerAction;closePortableProductionDangerConfirm();
 if(action==='masterOff'&&wingMod.installed)openAerodynamicWingsDangerConfirm('masterOff');
 else if(action==='masterOff')continueSecretModRemoval();
 else setPortableProductionMod(false);
}
function openTreeSaplingsDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Tree Saplings.','bad');return;}
 secretTreeSaplingsDangerAction=action;
 var ack=document.getElementById('treeSaplingsDangerAck');ack.checked=false;
 document.getElementById('treeSaplingsDangerConfirmButton').disabled=true;
 document.getElementById('treeSaplingsDangerModal').className='hotfix-modal cannon-danger-modal show';
}
function updateTreeSaplingsDangerConfirm(){document.getElementById('treeSaplingsDangerConfirmButton').disabled=!document.getElementById('treeSaplingsDangerAck').checked;}
function closeTreeSaplingsDangerConfirm(){document.getElementById('treeSaplingsDangerModal').className='hotfix-modal cannon-danger-modal';document.getElementById('treeSaplingsDangerAck').checked=false;secretTreeSaplingsDangerAction='';}
function treeSaplingsDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('treeSaplingsDangerModal'))closeTreeSaplingsDangerConfirm();}
function confirmTreeSaplingsDangerChange(){
 if(!document.getElementById('treeSaplingsDangerAck').checked)return;
 var action=secretTreeSaplingsDangerAction;closeTreeSaplingsDangerConfirm();
 if(action==='masterOff'&&secretNetworkStorageChestInstalled)openNetworkStorageChestDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretWirelessVacuumPipeInstalled)openWirelessVacuumPipeDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretRaidDetectorInstalled)openRaidDetectorDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretBetterPlasmaDrillsInstalled)openPlasmaDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretDualFluidCannonInstalled)openCannonDangerConfirm('masterOff');
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else setTreeSaplingsMod(false);
}
function openNetworkStorageChestDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Network Storage Chest.','bad');return;}
 secretNetworkStorageChestDangerAction=action;
 var ack=document.getElementById('networkStorageChestDangerAck');ack.checked=false;
 document.getElementById('networkStorageChestDangerConfirmButton').disabled=true;
 document.getElementById('networkStorageChestDangerModal').className='hotfix-modal cannon-danger-modal show';
}
function updateNetworkStorageChestDangerConfirm(){document.getElementById('networkStorageChestDangerConfirmButton').disabled=!document.getElementById('networkStorageChestDangerAck').checked;}
function closeNetworkStorageChestDangerConfirm(){document.getElementById('networkStorageChestDangerModal').className='hotfix-modal cannon-danger-modal';document.getElementById('networkStorageChestDangerAck').checked=false;secretNetworkStorageChestDangerAction='';}
function networkStorageChestDangerBackdropClick(e){e=e||window.event;if((e.target||e.srcElement)===document.getElementById('networkStorageChestDangerModal'))closeNetworkStorageChestDangerConfirm();}
function confirmNetworkStorageChestDangerChange(){
 if(!document.getElementById('networkStorageChestDangerAck').checked)return;
 var action=secretNetworkStorageChestDangerAction;closeNetworkStorageChestDangerConfirm();
 if(action==='masterOff'&&secretWirelessVacuumPipeInstalled)openWirelessVacuumPipeDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretRaidDetectorInstalled)openRaidDetectorDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretBetterPlasmaDrillsInstalled)openPlasmaDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretDualFluidCannonInstalled)openCannonDangerConfirm('masterOff');
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else setNetworkStorageChestMod(false);
}
function openWirelessVacuumPipeDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Wireless Vacuum Pipe.','bad');return;}
 secretWirelessVacuumPipeDangerAction=action;
 var ack=document.getElementById('wirelessVacuumPipeDangerAck');
 ack.checked=false;
 document.getElementById('wirelessVacuumPipeDangerConfirmButton').disabled=true;
 document.getElementById('wirelessVacuumPipeDangerModal').className='hotfix-modal cannon-danger-modal show';
 window.setTimeout(function(){document.getElementById('wirelessVacuumPipeDangerCancel').focus();},30);
}
function updateWirelessVacuumPipeDangerConfirm(){
 document.getElementById('wirelessVacuumPipeDangerConfirmButton').disabled=!document.getElementById('wirelessVacuumPipeDangerAck').checked;
}
function closeWirelessVacuumPipeDangerConfirm(){
 document.getElementById('wirelessVacuumPipeDangerModal').className='hotfix-modal cannon-danger-modal';
 document.getElementById('wirelessVacuumPipeDangerAck').checked=false;
 secretWirelessVacuumPipeDangerAction='';
}
function wirelessVacuumPipeDangerBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('wirelessVacuumPipeDangerModal'))closeWirelessVacuumPipeDangerConfirm();
}
function confirmWirelessVacuumPipeDangerChange(){
 if(!document.getElementById('wirelessVacuumPipeDangerAck').checked)return;
 var action=secretWirelessVacuumPipeDangerAction;
 closeWirelessVacuumPipeDangerConfirm();
 if(action==='masterOff'&&secretRaidDetectorInstalled)openRaidDetectorDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretBetterPlasmaDrillsInstalled)openPlasmaDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretDualFluidCannonInstalled)openCannonDangerConfirm('masterOff');
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else setWirelessVacuumPipeMod(false);
}
function openRaidDetectorDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Raid Detector.','bad');return;}
 secretRaidDetectorDangerAction=action;
 var ack=document.getElementById('raidDetectorDangerAck');
 ack.checked=false;
 document.getElementById('raidDetectorDangerConfirmButton').disabled=true;
 document.getElementById('raidDetectorDangerModal').className='hotfix-modal cannon-danger-modal show';
 window.setTimeout(function(){document.getElementById('raidDetectorDangerCancel').focus();},30);
}
function updateRaidDetectorDangerConfirm(){
 document.getElementById('raidDetectorDangerConfirmButton').disabled=!document.getElementById('raidDetectorDangerAck').checked;
}
function closeRaidDetectorDangerConfirm(){
 document.getElementById('raidDetectorDangerModal').className='hotfix-modal cannon-danger-modal';
 document.getElementById('raidDetectorDangerAck').checked=false;
 secretRaidDetectorDangerAction='';
}
function raidDetectorDangerBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('raidDetectorDangerModal'))closeRaidDetectorDangerConfirm();
}
function confirmRaidDetectorDangerChange(){
 if(!document.getElementById('raidDetectorDangerAck').checked)return;
 var action=secretRaidDetectorDangerAction;
 closeRaidDetectorDangerConfirm();
 if(action==='masterOff'&&secretBetterPlasmaDrillsInstalled)openPlasmaDangerConfirm('masterOff');
 else if(action==='masterOff'&&secretDualFluidCannonInstalled)openCannonDangerConfirm('masterOff');
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else setRaidDetectorMod(false);
}
function openPlasmaDangerConfirm(action){
 if(gameRunning){showSecretModFeedback('Close Scrap Mechanic completely before removing Better Plasma Drills.','bad');return;}
 secretPlasmaDangerAction=action;
 var ack=document.getElementById('plasmaDangerAck');
 ack.checked=false;
 document.getElementById('plasmaDangerConfirmButton').disabled=true;
 document.getElementById('plasmaDangerModal').className='hotfix-modal cannon-danger-modal show';
 window.setTimeout(function(){document.getElementById('plasmaDangerCancel').focus();},30);
}
function updatePlasmaDangerConfirm(){
 document.getElementById('plasmaDangerConfirmButton').disabled=!document.getElementById('plasmaDangerAck').checked;
}
function closePlasmaDangerConfirm(){
 document.getElementById('plasmaDangerModal').className='hotfix-modal cannon-danger-modal';
 document.getElementById('plasmaDangerAck').checked=false;
 secretPlasmaDangerAction='';
}
function plasmaDangerBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('plasmaDangerModal'))closePlasmaDangerConfirm();
}
function confirmPlasmaDangerChange(){
 if(!document.getElementById('plasmaDangerAck').checked)return;
 var action=secretPlasmaDangerAction;
 closePlasmaDangerConfirm();
 if(action==='masterOff'&&secretDualFluidCannonInstalled)openCannonDangerConfirm('masterOff');
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else setBetterPlasmaDrillsMod(false);
}
function openCannonDangerConfirm(action){
 if(gameRunning){
  showSecretModFeedback('Close Scrap Mechanic completely before removing Dual-Fluid Water Cannon.','bad');
  return;
 }
 secretCannonDangerAction=action;
 var button=document.getElementById('cannonDangerConfirmButton');
 var ack=document.getElementById('cannonDangerAck');
 ack.checked=false;
 button.disabled=true;
 button.innerHTML='<span>!</span>'+(action==='removeBoth'?'REMOVE CANNON + FERTILIZER':(action==='masterOff'?'DISABLE ALL SECRET MODS':'DISABLE CANNON MOD'));
 document.getElementById('cannonDangerModal').className='hotfix-modal cannon-danger-modal show';
 window.setTimeout(function(){document.getElementById('cannonDangerCancel').focus();},30);
}
function updateCannonDangerConfirm(){
 var ack=document.getElementById('cannonDangerAck');
 document.getElementById('cannonDangerConfirmButton').disabled=!ack.checked;
}
function closeCannonDangerConfirm(){
 document.getElementById('cannonDangerModal').className='hotfix-modal cannon-danger-modal';
 document.getElementById('cannonDangerAck').checked=false;
 secretCannonDangerAction='';
}
function cannonDangerBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('cannonDangerModal'))closeCannonDangerConfirm();
}
function confirmCannonDangerChange(){
 if(!document.getElementById('cannonDangerAck').checked)return;
 var action=secretCannonDangerAction;
 closeCannonDangerConfirm();
 if(action==='removeBoth')setChemicalFertilizerMod(false);
 else if(action==='masterOff')disableAllSecretModsConfirmed();
 else if(action==='cannonOnly')setDualFluidCannonMod(false);
}
function completeTutorialPrompt(){
 try{window.external.CompleteTutorialPrompt();}catch(e){}
}
function showTutorialPrompt(){
 if(operationBusy||tutorialActive)return;
 closeSaveMenu();closeSecretMods();
 document.getElementById('onboardModal').className='onboard-modal show';
 window.setTimeout(function(){var button=document.getElementById('onboardStart');if(button)button.focus();},30);
}
function checkFirstRunTutorial(){
 if(operationBusy){
  if(tutorialOfferChecks++<20)window.setTimeout(checkFirstRunTutorial,250);
  return;
 }
 try{if(window.external.ShouldOfferTutorial())showTutorialPrompt();}catch(e){}
}
function acceptTutorial(){
 completeTutorialPrompt();
 document.getElementById('onboardModal').className='onboard-modal';
 startTutorial();
}
function declineTutorial(){
 completeTutorialPrompt();
 document.getElementById('onboardModal').className='onboard-modal';
 window.setTimeout(maybeShowPendingUpdate,180);
}
function openHelp(){
 if(operationBusy||tutorialActive)return;
 closeSaveMenu();closeHotfixConfirm();closeSecretMods();
 document.getElementById('helpStatus').className='help-status';
 document.getElementById('helpStatus').innerText='Tutorial controls are available here whenever you need them.';
 document.getElementById('helpModal').className='help-modal show';
 scheduleMachineryScrollbars();
 window.setTimeout(scheduleMachineryScrollbars,380);
}
function closeHelp(){
 stopSmoothScroll(document.getElementById('helpBody'));
 document.getElementById('helpModal').className='help-modal';
 scheduleMachineryScrollbars();
 window.setTimeout(maybeShowPendingUpdate,180);
}
function helpBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('helpModal'))closeHelp();
}
function replayTutorial(){closeHelp();startTutorial();}
function resetTutorialPrompt(){
 try{window.external.ResetTutorialPrompt();}catch(e){}
 var status=document.getElementById('helpStatus');
 status.className='help-status good';
 status.innerText='FIRST-RUN PROMPT RESET — it will be offered the next time ScrapLab starts.';
}
function startTutorial(){
 if(operationBusy)return;
 closeHelp();closeHotfixConfirm();closeSecretMods();
 document.getElementById('onboardModal').className='onboard-modal';
 tutorialActive=true;tutorialIndex=0;
 var tutorialPane=document.getElementById('appScroll');
 stopSmoothScroll(tutorialPane);
 tutorialStartScroll=tutorialPane.scrollTop;
 tutorialResultHtml=document.getElementById('result').innerHTML;
 renderTutorialDiagnostics();
 document.getElementById('tutorial').className='tutorial show';
 showTutorialStep();
}
function renderTutorialDiagnostics(){
 var example={
  Success:true,DatabaseStatus:'ok',SaveVersion:28,GameTick:'12,458,920',RaidCount:1,Size:'31.1 MB',CanClear:false,
  OrphanedRaidCropCount:0,UnreadableRaidCropCount:0,UnreleasableRaidCropCount:0,CanRepairOrphanedCrops:false,
  DroppedItemsScanned:true,DroppedItemCount:1,DroppedItemQuantity:3,ExpiredDroppedItemCount:0,CanClearDroppedItems:false,CanClearExpiredDroppedItems:false,UnreadableDroppedItemCount:0,DroppedItemIcons:{},
  Warnings:['TUTORIAL EXAMPLE — sample raid data only. No save has been opened or changed.'],
  Raids:[{
   Number:1,Tier:4,Key:'EXAMPLE RAID RECORD · SAMPLE DATA',ThreatValue:824,MaximumThreatValue:1000,
   State:'WAVE STORED',PlannedEnemyCount:7,SpawnGroups:2,WorldSlot:11,WorldName:'Warehouse 2 - Floor 3',Center:{X:873,Y:107,Z:47},
   TrackedCrops:53,StaleCropReferences:53,LiveRaiderReferences:0,TickCounter:4872,TimeoutTick:4890,
   Enemies:[{Name:'Haybot',Quantity:4},{Name:'Totebot',Quantity:2},{Name:'Tapebot',Quantity:1}],
   Crops:[{Name:'Tomato',Quantity:31},{Name:'Broccoli',Quantity:22}],
   SavedTick:12454102,LastSpawnTick:12449230,NeedsSpawnPoints:false,PlantingRecords:53,LooksStuck:true,
   Notes:['This example shows the kind of raid information ScrapLab reads from a real world.']
  }],
  DroppedItems:[{
   EntityId:4223,WorldId:1,WorldName:'Overworld',CellX:-37,CellY:-42,Uuid:'db66f0b1-0c50-4b74-bdc7-771374204b1f',
   Name:'Big Wheel',Description:'A large wheel dropped from an inventory.',Quantity:3,ValueScore:420,ValueTier:'VALUABLE',
   DropType:'Loose pickup',Position:{X:-2624.4,Y:-2349.7,Z:8.0},KillTick:12601000,
   RemainingSeconds:3552,Expired:false,Epic:false,QuestItem:false
  }]
 };
 renderAnalysis(example);
 var result=document.getElementById('result');
 var raids=result.getElementsByClassName('raid');
 if(raids.length){
  var heads=raids[0].getElementsByClassName('raid-head');
  (heads.length?heads[0]:raids[0]).id='tutorialRaidExample';
 }
 var patchButton=document.getElementById('installHotfixBtn');
 if(patchButton){patchButton.disabled=true;patchButton.title='Disabled during the tutorial';}
}
function tutorialTarget(step){
 var target=document.getElementById(step.target);
 if(!target&&step.fallback)target=document.getElementById(step.fallback);
 return target||document.getElementById('identityPanel');
}
function showTutorialStep(){
 if(!tutorialActive)return;
 var step=tutorialSteps[tutorialIndex],target=tutorialTarget(step);
 var pane=document.getElementById('appScroll'),rect=target.getBoundingClientRect();
 var viewportHeight=window.innerHeight||document.documentElement.clientHeight;
 if(target!==document.getElementById('helpBtn')&&(rect.top<52||rect.bottom>viewportHeight-18)){
  var desired=pane.scrollTop+rect.top-82;
  pane.scrollTop=Math.max(0,Math.min(pane.scrollHeight-pane.clientHeight,desired));
  rect=target.getBoundingClientRect();
 }
 var numberText=step.badge;
 var numberNode=document.getElementById('tutorialNumber');
 if(typeof numberNode.textContent!=='undefined')numberNode.textContent=numberText;else numberNode.innerText=numberText;
 document.getElementById('tutorialLabel').innerText=step.label;
 document.getElementById('tutorialTitle').innerText=step.title;
 document.getElementById('tutorialText').innerText=step.text;
 document.getElementById('tutorialTip').innerText=step.tip;
 var progress='';
 for(var i=0;i<tutorialSteps.length;i++)progress+='<i class=""'+(i<tutorialIndex?'done':(i===tutorialIndex?'current':''))+'""></i>';
 document.getElementById('tutorialProgress').innerHTML=progress;
 document.getElementById('tutorialBack').disabled=tutorialIndex===0;
 document.getElementById('tutorialNext').innerText=tutorialIndex===tutorialSteps.length-1?'FINISH':'NEXT';
 positionTutorial(target);
 var card=document.getElementById('tutorialCard');
 card.className='tutorial-card';
 card.offsetWidth;
 card.className='tutorial-card enter';
 document.getElementById('tutorialNext').focus();
}
function positionTutorial(target){
 if(!tutorialActive)return;
 var viewportWidth=window.innerWidth||document.documentElement.clientWidth;
 var viewportHeight=window.innerHeight||document.documentElement.clientHeight;
 var rect=target.getBoundingClientRect(),pad=8;
 var titleBarTarget=target===document.getElementById('helpBtn');
 var minimumTop=titleBarTarget?0:43;
 var left=Math.max(8,rect.left-pad),top=Math.max(minimumTop,rect.top-pad);
 var right=Math.min(viewportWidth-8,rect.right+pad),bottom=Math.min(viewportHeight-8,rect.bottom+pad);
 if(right-left<34){left=Math.max(8,(rect.left+rect.right)/2-17);right=left+34;}
 if(bottom-top<34){top=Math.max(minimumTop,(rect.top+rect.bottom)/2-17);bottom=Math.min(viewportHeight-8,top+34);}
 var focus=document.getElementById('tutorialFocus');
 focus.style.left=Math.round(left)+'px';focus.style.top=Math.round(top)+'px';
 focus.style.width=Math.round(right-left)+'px';focus.style.height=Math.round(bottom-top)+'px';
 setTutorialShade('tutorialShadeTop',0,0,viewportWidth,top);
 setTutorialShade('tutorialShadeRight',right,top,Math.max(0,viewportWidth-right),Math.max(0,bottom-top));
 setTutorialShade('tutorialShadeBottom',0,bottom,viewportWidth,Math.max(0,viewportHeight-bottom));
 setTutorialShade('tutorialShadeLeft',0,top,left,Math.max(0,bottom-top));
 var card=document.getElementById('tutorialCard'),cardWidth=card.offsetWidth,cardHeight=card.offsetHeight;
 var gap=15,cardLeft,cardTop;
 if(viewportHeight-bottom>=cardHeight+gap){
  cardLeft=(left+right-cardWidth)/2;cardTop=bottom+gap;
 }else if(top>=cardHeight+gap+42){
  cardLeft=(left+right-cardWidth)/2;cardTop=top-cardHeight-gap;
 }else if(viewportWidth-right>=cardWidth+gap){
  cardLeft=right+gap;cardTop=(top+bottom-cardHeight)/2;
 }else if(left>=cardWidth+gap){
  cardLeft=left-cardWidth-gap;cardTop=(top+bottom-cardHeight)/2;
 }else{
  cardLeft=viewportWidth-cardWidth-18;cardTop=viewportHeight-cardHeight-18;
 }
 cardLeft=Math.max(14,Math.min(viewportWidth-cardWidth-14,cardLeft));
 cardTop=Math.max(48,Math.min(viewportHeight-cardHeight-14,cardTop));
 card.style.left=Math.round(cardLeft)+'px';card.style.top=Math.round(cardTop)+'px';
}
function setTutorialShade(id,left,top,width,height){
 var shade=document.getElementById(id);
 shade.style.left=Math.round(left)+'px';shade.style.top=Math.round(top)+'px';
 shade.style.width=Math.round(width)+'px';shade.style.height=Math.round(height)+'px';
}
function nextTutorialStep(){
 if(tutorialIndex>=tutorialSteps.length-1){finishTutorial();return;}
 tutorialIndex++;showTutorialStep();
}
function previousTutorialStep(){
 if(tutorialIndex<=0)return;
 tutorialIndex--;showTutorialStep();
}
function skipTutorial(){finishTutorial();}
function finishTutorial(){
 completeTutorialPrompt();
 tutorialActive=false;
 document.getElementById('tutorial').className='tutorial';
 document.getElementById('result').innerHTML=tutorialResultHtml;
 tutorialResultHtml='';
 document.getElementById('appScroll').scrollTop=tutorialStartScroll;
 updateScrollBar();
 pollGameProcess();
 window.setTimeout(maybeShowPendingUpdate,180);
}
function requestUiFrame(callback){
 var request=window.requestAnimationFrame||window.msRequestAnimationFrame;
 if(request)return request.call(window,callback);
 return window.setTimeout(callback,16);
}
function setScrollActive(active){
 var body=document.body,name=body.className||'',padded=' '+name+' ';
 if(active&&padded.indexOf(' scroll-active ')<0)body.className=(name+' scroll-active').replace(/^\s+|\s+$/g,'');
 if(!active&&padded.indexOf(' scroll-active ')>=0)body.className=padded.replace(' scroll-active ',' ').replace(/^\s+|\s+$/g,'');
}
function markScrollActive(){
 setScrollActive(true);
 if(scrollIdleTimer)window.clearTimeout(scrollIdleTimer);
 scrollIdleTimer=window.setTimeout(function(){setScrollActive(false);scrollIdleTimer=0;},140);
}
function scheduleScrollUi(){
 if(scrollUiQueued)return;
 scrollUiQueued=true;
 requestUiFrame(function(){
  scrollUiQueued=false;
  updateScrollBar();
  if(tutorialActive)positionTutorial(tutorialTarget(tutorialSteps[tutorialIndex]));
 });
}
function updateScrollBar(){
 var pane=document.getElementById('appScroll'),track=document.getElementById('scrollTrack'),thumb=document.getElementById('scrollThumb');
 if(!pane||!track||!thumb)return;
 var viewport=pane.clientHeight,total=pane.scrollHeight;
 var hazard=document.getElementById('mainHazard'),hazardClass=pane.scrollTop>12?'hazard paused':'hazard';
 if(hazard&&hazard.className!==hazardClass)hazard.className=hazardClass;
 if(total<=viewport+1){if(track.className!=='scroll-track')track.className='scroll-track';return;}
 if(track.className!=='scroll-track show')track.className='scroll-track show';
 var usable=track.clientHeight-4;
 var thumbHeight=Math.max(38,Math.floor(usable*viewport/total));
 var travel=usable-thumbHeight;
 var maxScroll=total-viewport;
 var top=2+(maxScroll>0?Math.round(travel*pane.scrollTop/maxScroll):0);
 var heightValue=thumbHeight+'px',topValue=top+'px';
 if(thumb.style.height!==heightValue)thumb.style.height=heightValue;
 if(thumb.style.top!==topValue)thumb.style.top=topValue;
}
function stopSmoothScroll(pane){
 smoothScrollRunning=false;
 if(pane){smoothScrollPane=pane;smoothScrollTarget=pane.scrollTop;}
}
function runSmoothScroll(pane){
 if(!smoothScrollRunning||smoothScrollPane!==pane)return;
 var distance=smoothScrollTarget-pane.scrollTop;
 if(Math.abs(distance)<.7){
  pane.scrollTop=Math.round(smoothScrollTarget);
 smoothScrollRunning=false;
  return;
 }
 markScrollActive();
 var movement=distance*.24;
 if(Math.abs(movement)<1)movement=distance<0?-1:1;
 pane.scrollTop=pane.scrollTop+movement;
 requestUiFrame(function(){runSmoothScroll(pane);});
}
function smoothWheelInput(pane,e,cancelBubble){
 e=e||window.event;
 var delta=typeof e.wheelDelta!=='undefined'?-e.wheelDelta:(e.detail||0)*40;
 if(!delta)return true;
 if(smoothScrollPane!==pane){
  smoothScrollRunning=false;
  smoothScrollPane=pane;
  smoothScrollTarget=pane.scrollTop;
 }
 var direction=delta<0?-1:1;
 var amount=Math.max(32,Math.min(180,Math.abs(delta)*.85))*direction;
 var maximum=Math.max(0,pane.scrollHeight-pane.clientHeight);
 if(!smoothScrollRunning)smoothScrollTarget=pane.scrollTop;
 smoothScrollTarget=Math.max(0,Math.min(maximum,smoothScrollTarget+amount));
 if(!smoothScrollRunning){
  smoothScrollRunning=true;
  requestUiFrame(function(){runSmoothScroll(pane);});
 }
 if(cancelBubble)e.cancelBubble=true;
 e.returnValue=false;if(e.preventDefault)e.preventDefault();return false;
}
function nestedScrollTarget(node,pane){
 while(node&&node!==pane){
  var className=' '+String(node.className||'')+' ';
  if(className.indexOf(' save-menu ')>=0)return true;
  node=node.parentNode;
 }
 return false;
}
function registerMachineryScrollbar(id,zIndex){
 var pane=document.getElementById(id);
 if(!pane)return;
 var track=document.createElement('div'),thumb=document.createElement('div');
 track.className='machinery-scroll-track';track.style.zIndex=String(zIndex||110);
 track.setAttribute('role','scrollbar');track.setAttribute('aria-controls',id);
 track.setAttribute('aria-orientation','vertical');track.setAttribute('aria-valuemin','0');
 thumb.className='machinery-scroll-thumb';track.appendChild(thumb);document.body.appendChild(track);
 var entry={pane:pane,track:track,thumb:thumb};machineryScrollbars.push(entry);
 /* Use an event listener instead of assigning onscroll. Several virtualized views
    already own an inline/property handler that requests their next data window. */
 pane.addEventListener('scroll',function(){
  if(!smoothScrollRunning||smoothScrollPane!==pane)smoothScrollTarget=pane.scrollTop;
  markScrollActive();updateMachineryScrollbar(entry);
 });
 pane.onmousewheel=function(e){return smoothWheelInput(pane,e,true);};
 pane.onmouseenter=function(){updateMachineryScrollbar(entry);};
 thumb.onmousedown=function(e){
  e=e||window.event;stopSmoothScroll(pane);
  machineryScrollDrag={entry:entry,y:e.clientY,top:parseInt(thumb.style.top,10)||2};
  thumb.className='machinery-scroll-thumb dragging';
  if(e.stopPropagation)e.stopPropagation();e.cancelBubble=true;
  if(e.preventDefault)e.preventDefault();return false;
 };
 track.onmousedown=function(e){
  e=e||window.event;if((e.target||e.srcElement)===thumb)return false;
  stopSmoothScroll(pane);
  var rect=track.getBoundingClientRect(),usable=Math.max(1,track.clientHeight-4-thumb.offsetHeight);
  var top=Math.max(0,Math.min(usable,e.clientY-rect.top-2-thumb.offsetHeight/2));
  pane.scrollTop=usable>0?top/usable*Math.max(0,pane.scrollHeight-pane.clientHeight):0;
  updateMachineryScrollbar(entry);
  if(e.preventDefault)e.preventDefault();return false;
 };
 track.onclick=function(e){e=e||window.event;e.cancelBubble=true;if(e.stopPropagation)e.stopPropagation();return false;};
 updateMachineryScrollbar(entry);
}
function updateMachineryScrollbar(entry){
 if(!entry||!entry.pane)return;
 var pane=entry.pane,track=entry.track,thumb=entry.thumb;
 var viewport=pane.clientHeight,total=pane.scrollHeight,rect=pane.getBoundingClientRect();
 var visible=pane.offsetWidth>0&&viewport>0&&rect.bottom>rect.top+8&&rect.right>rect.left+8;
 if(!visible||total<=viewport+1){track.className='machinery-scroll-track';track.setAttribute('aria-hidden','true');return;}
 track.className='machinery-scroll-track show';track.setAttribute('aria-hidden','false');
 track.style.left=Math.round(rect.right-15)+'px';track.style.top=Math.round(rect.top+3)+'px';
 track.style.height=Math.max(28,Math.round(rect.bottom-rect.top-6))+'px';
 var usable=Math.max(1,track.clientHeight-4),height=Math.min(usable,Math.max(34,Math.floor(usable*viewport/total)));
 var travel=Math.max(0,usable-height),maximum=Math.max(0,total-viewport),top=2+(maximum?Math.round(travel*pane.scrollTop/maximum):0);
 thumb.style.height=height+'px';thumb.style.top=top+'px';
 track.setAttribute('aria-valuemax',String(maximum));track.setAttribute('aria-valuenow',String(Math.round(pane.scrollTop)));
}
function refreshMachineryScrollbars(){
 machineryScrollRefreshQueued=false;
 for(var i=0;i<machineryScrollbars.length;i++)updateMachineryScrollbar(machineryScrollbars[i]);
}
function scheduleMachineryScrollbars(){
 if(machineryScrollRefreshQueued)return;
 machineryScrollRefreshQueued=true;requestUiFrame(refreshMachineryScrollbars);
}
function setupMachineryScrollbars(){
 registerMachineryScrollbar('saveMenu',45);
 registerMachineryScrollbar('helpBody',145);
 registerMachineryScrollbar('secretCategoryNav',105);
 registerMachineryScrollbar('secretModsList',105);
 registerMachineryScrollbar('gameplayBatchPreviewList',205);
 registerMachineryScrollbar('gameplayBatchResultList',205);
 registerMachineryScrollbar('creationResultScroll',120);
 registerMachineryScrollbar('creationInspectorScroll',120);
 registerMachineryScrollbar('creationReviewList',225);
 scheduleMachineryScrollbars();
}
function setupScrollBar(){
 var pane=document.getElementById('appScroll'),track=document.getElementById('scrollTrack'),thumb=document.getElementById('scrollThumb');
 smoothScrollPane=pane;smoothScrollTarget=pane.scrollTop;
 pane.onscroll=function(){
  if(!smoothScrollRunning)smoothScrollTarget=pane.scrollTop;
  markScrollActive();
  scheduleScrollUi();
 };
 pane.onmousewheel=function(e){
  e=e||window.event;
  if(nestedScrollTarget(e.target||e.srcElement,pane))return true;
  return smoothWheelInput(pane,e,false);
 };
 thumb.onmousedown=function(e){
  e=e||window.event;stopSmoothScroll(pane);scrollDrag=true;scrollDragY=e.clientY;scrollDragTop=parseInt(thumb.style.top,10)||2;
  thumb.className='scroll-thumb dragging';if(e.preventDefault)e.preventDefault();return false;
 };
 track.onmousedown=function(e){
  e=e||window.event;if(e.srcElement===thumb||e.target===thumb)return;
  stopSmoothScroll(pane);
  var rect=track.getBoundingClientRect(),ratio=(e.clientY-rect.top)/track.clientHeight;
  pane.scrollTop=Math.max(0,Math.min(pane.scrollHeight-pane.clientHeight,ratio*(pane.scrollHeight-pane.clientHeight)));
 };
 document.onmousemove=function(e){
 if(itemSummaryScrollDrag){
   e=e||window.event;
   var summaryPane=document.getElementById('itemSummaryList'),summaryTrack=document.getElementById('itemSummaryScrollTrack'),summaryThumb=document.getElementById('itemSummaryScrollThumb');
   var summaryUsable=Math.max(0,summaryTrack.clientHeight-30-summaryThumb.offsetHeight);
   var summaryTop=Math.max(15,Math.min(15+summaryUsable,itemSummaryScrollDragTop+e.clientY-itemSummaryScrollDragY));
   summaryThumb.style.top=summaryTop+'px';
   summaryPane.scrollTop=summaryUsable>0?(summaryTop-15)/summaryUsable*(summaryPane.scrollHeight-summaryPane.clientHeight):0;
   return;
  }
  if(machineryScrollDrag){
   e=e||window.event;
   var machineEntry=machineryScrollDrag.entry,machineThumb=machineEntry.thumb,machinePane=machineEntry.pane;
   var machineUsable=Math.max(0,machineEntry.track.clientHeight-4-machineThumb.offsetHeight);
   var machineTop=Math.max(2,Math.min(2+machineUsable,machineryScrollDrag.top+e.clientY-machineryScrollDrag.y));
   machineThumb.style.top=machineTop+'px';
   machinePane.scrollTop=machineUsable>0?(machineTop-2)/machineUsable*Math.max(0,machinePane.scrollHeight-machinePane.clientHeight):0;
   return;
  }
  if(!scrollDrag)return;e=e||window.event;
  var usable=track.clientHeight-4-thumb.offsetHeight;
  var top=Math.max(2,Math.min(2+usable,scrollDragTop+e.clientY-scrollDragY));
  pane.scrollTop=usable>0?(top-2)/usable*(pane.scrollHeight-pane.clientHeight):0;
 };
 document.onmouseup=function(){
 if(itemSummaryScrollDrag){itemSummaryScrollDrag=false;updateItemSummaryScroll();}
  if(machineryScrollDrag){machineryScrollDrag.entry.thumb.className='machinery-scroll-thumb';machineryScrollDrag=null;refreshMachineryScrollbars();}
 if(scrollDrag){scrollDrag=false;thumb.className='scroll-thumb';}
 };
 window.onresize=function(){
  stopSmoothScroll(pane);
  scheduleScrollUi();
  scheduleMachineryScrollbars();
 };
 updateScrollBar();
 setupMachineryScrollbars();
}

function esc(value){
 if(value===null||typeof value==='undefined')return '';
 return String(value).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/""/g,'&quot;').replace(/'/g,'&#39;');
}
function parseResult(text){
 try{return JSON.parse(String(text));}catch(e){return {Success:false,Error:'The utility returned unreadable data: '+e.message};}
}
function busyPhase(value){
 if(value>=100)return 'COMPLETE';
 if(value>=82)return 'FINAL VERIFICATION';
 if(value>=58)return 'VALIDATING RESULTS';
 if(value>=30)return 'PROCESSING LOCAL DATA';
 if(value>=12)return 'READING FILES';
 return 'INITIALIZING';
}
function setBusyProgress(value,phase){
 busyProgressValue=Math.max(0,Math.min(100,Number(value)||0));
 var fill=document.getElementById('busyProgressFill'),percent=document.getElementById('busyPercent'),label=document.getElementById('busyPhase');
 if(fill)fill.style.width=Math.round(busyProgressValue)+'%';
 if(percent)percent.innerText=Math.round(busyProgressValue)+'%';
 if(label)label.innerText=phase||busyPhase(busyProgressValue);
}
function resetBusyProgress(){
 var fill=document.getElementById('busyProgressFill');
 if(fill){
  fill.style.transition='none';fill.style.width='0%';
  var ignored=fill.offsetWidth;
  fill.style.transition='';
 }
 busyProgressValue=0;
 var percent=document.getElementById('busyPercent'),label=document.getElementById('busyPhase');
 if(percent)percent.innerText='0%';if(label)label.innerText='INITIALIZING';
}
function startBusyProgress(){
 if(busyProgressTimer)window.clearInterval(busyProgressTimer);
 if(busyHideTimer)window.clearTimeout(busyHideTimer);
 var token=++busyProgressToken;
 resetBusyProgress();
 window.setTimeout(function(){if(token===busyProgressToken)setBusyProgress(4);},25);
 busyProgressTimer=window.setInterval(function(){
  if(token!==busyProgressToken)return;
  var ceiling=89;
  if(busyProgressValue>=ceiling)return;
  var step=busyProgressValue<28?4:(busyProgressValue<62?2:.65);
  setBusyProgress(Math.min(ceiling,busyProgressValue+step));
 },85);
}
function finishBusyProgress(){
 var token=busyProgressToken;
 if(busyProgressTimer){window.clearInterval(busyProgressTimer);busyProgressTimer=0;}
 setBusyProgress(100,'COMPLETE');
 busyHideTimer=window.setTimeout(function(){
  if(token!==busyProgressToken)return;
  document.getElementById('busy').className='busy';
  operationBusy=false;applyGameLock(gameRunning);resetBusyProgress();
  window.setTimeout(maybeShowPendingUpdate,180);
 },220);
}
function busyLeadDelay(){return 520;}
function busy(show,title,text){
 if(show){
  operationBusy=true;
  document.getElementById('busyTitle').innerText=title||'WORKING';
  document.getElementById('busyText').innerText=text||'Local operation in progress.';
  document.getElementById('busy').className='busy show';
  startBusyProgress();applyGameLock(gameRunning);
 }else{
  finishBusyProgress();
 }
}
function boot(){
 document.onclick=function(){closeSaveMenu();window.setTimeout(maybeShowPendingUpdate,180);};
 document.onkeydown=function(e){
  e=e||window.event;
  var key=e.keyCode||e.which;
  if(tutorialActive){
   if(key===27)skipTutorial();
   else if(key===37)previousTutorialStep();
   else if(key===39||key===13)nextTutorialStep();
   if(e.preventDefault)e.preventDefault();
   return false;
  }
  if(key===27&&document.getElementById('updateModal').className.indexOf('show')>=0){closeUpdateModal();return false;}
  if(key===27&&document.getElementById('itemSummaryModal').className.indexOf('show')>=0){closeItemSummary();return false;}
  if(key===27&&document.getElementById('itemClearModal').className.indexOf('show')>=0){closeItemClearConfirm();return false;}
  if(key===27&&document.getElementById('helpModal').className.indexOf('show')>=0){closeHelp();return false;}
  if(key===27&&document.getElementById('onboardModal').className.indexOf('show')>=0){declineTutorial();return false;}
    if(key===27&&document.getElementById('portableProductionDangerModal').className.indexOf('show')>=0){closePortableProductionDangerConfirm();return false;}
    if(key===27&&document.getElementById('aerodynamicWingsDangerModal').className.indexOf('show')>=0){closeAerodynamicWingsDangerConfirm();return false;}
    if(key===27&&document.getElementById('treeSaplingsDangerModal').className.indexOf('show')>=0){closeTreeSaplingsDangerConfirm();return false;}
    if(key===27&&document.getElementById('networkStorageChestDangerModal').className.indexOf('show')>=0){closeNetworkStorageChestDangerConfirm();return false;}
    if(key===27&&document.getElementById('wirelessVacuumPipeDangerModal').className.indexOf('show')>=0){closeWirelessVacuumPipeDangerConfirm();return false;}
    if(key===27&&document.getElementById('raidDetectorDangerModal').className.indexOf('show')>=0){closeRaidDetectorDangerConfirm();return false;}
   if(key===27&&document.getElementById('plasmaDangerModal').className.indexOf('show')>=0){closePlasmaDangerConfirm();return false;}
   if(key===27&&document.getElementById('cannonDangerModal').className.indexOf('show')>=0){closeCannonDangerConfirm();return false;}
   if(key===27&&document.getElementById('stackSizeDiscardModal').className.indexOf('show')>=0){closeStackSizeDiscardConfirm();return false;}
   if(key===27&&document.getElementById('stackSizeModifierModal').className.indexOf('show')>=0){requestCloseStackSizeModifierOptions(false);return false;}
  if(key===27&&document.getElementById('developerCommandModal').className.indexOf('show')>=0){closeDeveloperCommandConfirm();return false;}
  if(key===27&&document.getElementById('dependencyModal').className.indexOf('show')>=0){closeDependencyConfirm();return false;}
  if(key===27&&document.getElementById('creationCleanupModal').className.indexOf('show')>=0){closeCreationCleanupReview();return false;}
  if(key===27&&document.getElementById('creationLayer').className.indexOf('show')>=0){closeCreationCleaner();return false;}
  if(key===27&&document.getElementById('secretModsLayer').className.indexOf('show')>=0){closeSecretMods();return false;}
  if(key===27)closeHotfixConfirm();
 };
 setupScrollBar();
 loadAppUpdateState();
 loadStackSizeModifierOptions();
 loadSecretModsState();
 refreshSaves();
 window.setInterval(pollGameProcess,1000);
 window.setTimeout(checkFirstRunTutorial,650);
 window.setTimeout(function(){checkForUpdates(false);},1800);
 window.setInterval(function(){checkForUpdates(false);},1800000);
}
function loadPath(path){
 if(!path)return;
 var direct={Path:String(path),Name:fileName(String(path)),Modified:'OPENED DIRECTLY',Size:'',UserFolder:''};
 direct=upsertSave(direct);selectSave(direct);analyzeSelected();
}
function fileName(path){
 var slash=Math.max(path.lastIndexOf('\\'),path.lastIndexOf('/'));
 return slash>=0?path.substring(slash+1):path;
}
function refreshSaves(){
 var state=parseResult(window.external.Discover());
 gameRunning=!!state.GameRunning;
 saveItems=[];
 if(state.Success&&state.Saves&&state.Saves.length){
  for(var i=0;i<state.Saves.length;i++)saveItems.push(state.Saves[i]);
  renderSaveMenu();selectSave(saveItems[0]);
 }else{
  currentPath='';renderSaveMenu();
  setSaveDisplay('NO SURVIVAL SAVES FOUND','Use Browse to locate a Chapter 2 .db file');
  document.getElementById('pathText').innerText=state.Error||'Use Browse to locate a .db survival save.';
 }
 renderGameBanner(gameRunning);
 updateScrollBar();
}
function renderGameBanner(running){
 document.getElementById('gameBanner').innerHTML=running
  ?'<div class=""banner banner-error""><b>WORLD ACCESS SAFETY LOCKED.</b> Scrap Mechanic is running, so ScrapLab will not open any save database. Close the game to unlock the controls automatically.</div>':'';
 applyGameLock(running);
 updateScrollBar();
}
function applyGameLock(running){
 var locked=!!running||!!operationBusy;
 var analyze=document.getElementById('analyzeBtn');
 var browse=document.getElementById('browseBtn');
 var display=document.getElementById('saveDisplay');
 if(analyze)analyze.disabled=locked||!currentPath;
 if(browse)browse.disabled=locked;
 if(display)display.disabled=locked;
 if(running)closeSaveMenu();
 refreshWorldActionLocks();
 renderSecretModsState();
}
function refreshWorldActionLocks(){
 var locked=!!gameRunning||!!operationBusy;
 var scanItems=document.getElementById('scanDroppedItemsBtn');
 var scanPerformance=document.getElementById('scanPerformanceBtn');
 var repairCrops=document.getElementById('repairOrphanedCropsBtn');
 var clearRaids=document.getElementById('clearAllBtn');
 var clearExpired=document.getElementById('clearExpiredItemsBtn');
 var clearDropped=document.getElementById('clearDroppedItemsBtn');
 var scanCreations=document.getElementById('scanCreationsBtn');
 if(scanItems)scanItems.disabled=locked;
 if(scanPerformance)scanPerformance.disabled=locked;
 if(repairCrops)repairCrops.disabled=locked||!lastAnalysis||!lastAnalysis.CanRepairOrphanedCrops;
 if(clearRaids)clearRaids.disabled=locked||!lastAnalysis||!lastAnalysis.CanClear;
 if(clearExpired)clearExpired.disabled=locked||!lastAnalysis||!lastAnalysis.CanClearExpiredDroppedItems;
 if(clearDropped)clearDropped.disabled=locked||!lastAnalysis||!lastAnalysis.CanClearDroppedItems;
 if(scanCreations)scanCreations.disabled=locked;
}
function ensureGameClosed(){
 var running=true;
 try{running=!!window.external.IsGameRunning();}catch(e){running=true;}
 gameRunning=running;
 renderGameBanner(running);
 if(running){
  setAnalysisGameState(true);
  return false;
 }
 return true;
}
function setAnalysisGameState(running){
 if(!lastAnalysis||!lastAnalysis.Success)return;
 var gameWarning='Scrap Mechanic is running. World analysis and repair controls are safety locked.';
 var warnings=[],existing=lastAnalysis.Warnings||[];
 for(var i=0;i<existing.length;i++)if(existing[i]!==gameWarning)warnings.push(existing[i]);
 if(running)warnings.push(gameWarning);
 lastAnalysis.Warnings=warnings;
 lastAnalysis.GameRunning=running;
 lastAnalysis.CanClear=!!(lastAnalysis.RaidManagerPresent&&lastAnalysis.RaidCount>0&&
  Number(lastAnalysis.UnreleasableRaidCropCount||0)===0&&
  String(lastAnalysis.DatabaseStatus).toLowerCase()==='ok'&&!running);
 lastAnalysis.CanRepairOrphanedCrops=!!(Number(lastAnalysis.OrphanedRaidCropCount||0)>0&&
  String(lastAnalysis.DatabaseStatus).toLowerCase()==='ok'&&!running);
 lastAnalysis.CanClearDroppedItems=!!(lastAnalysis.DroppedItemCount>0&&
  String(lastAnalysis.DatabaseStatus).toLowerCase()==='ok'&&!running);
 lastAnalysis.CanClearExpiredDroppedItems=!!(lastAnalysis.ExpiredDroppedItemCount>0&&
  String(lastAnalysis.DatabaseStatus).toLowerCase()==='ok'&&!running);
 renderAnalysis(lastAnalysis);
}
function pollGameProcess(){
 if(operationBusy||tutorialActive)return;
 try{
  var running=!!window.external.IsGameRunning();
  if(gameRunning===null){gameRunning=running;renderGameBanner(running);return;}
  if(running===gameRunning){if(!running&&commandUpgradePending)tryCommandUpgrade();return;}
  var wasRunning=gameRunning;
  gameRunning=running;
  renderGameBanner(running);
  if(wasRunning&&!running&&currentPath){
   analyzeSelected(true);
  }else{
   setAnalysisGameState(running);
  }
 }catch(e){}
}
function toggleSaveMenu(event){
 if(event)event.cancelBubble=true;
 if(gameRunning||operationBusy)return;
 var picker=document.getElementById('savePicker');
 picker.className=picker.className.indexOf(' open')>=0?'save-picker':'save-picker open';
 scheduleMachineryScrollbars();
 window.setTimeout(scheduleMachineryScrollbars,230);
}
function closeSaveMenu(){
 stopSmoothScroll(document.getElementById('saveMenu'));
 document.getElementById('savePicker').className='save-picker';
 scheduleMachineryScrollbars();
}
function setSaveDisplay(name,meta){
 document.getElementById('saveName').innerText=name||'UNNAMED WORLD';
 document.getElementById('saveMeta').innerText=meta||'SURVIVAL SAVE';
}
function saveMeta(item){
 var parts=[];
 if(item.Modified)parts.push(item.Modified);
 if(item.Size)parts.push(item.Size);
 if(item.UserFolder)parts.push(item.UserFolder);
 return parts.join('  |  ')||'SURVIVAL SAVE';
}
function renderSaveMenu(){
 var menu=document.getElementById('saveMenu');menu.innerHTML='';
 if(!saveItems.length){menu.innerHTML='<div class=""save-empty"">NO AUTOMATIC SAVES FOUND &mdash; USE BROWSE</div>';scheduleMachineryScrollbars();return;}
 for(var i=0;i<saveItems.length;i++){
  var item=saveItems[i],row=document.createElement('div');
  row.className='save-option'+(samePath(item.Path,currentPath)?' active':'');
  row._saveData=item;
  row.innerHTML='<span class=""option-name"">'+esc(item.Name)+'</span><span class=""option-meta"">'+esc(saveMeta(item))+'</span>';
  row.onclick=function(event){
   if(event)event.cancelBubble=true;
   if(gameRunning||operationBusy)return;
   selectSave(this._saveData);
  };
  menu.appendChild(row);
 }
 scheduleMachineryScrollbars();
}
function samePath(a,b){return String(a||'').toLowerCase()===String(b||'').toLowerCase();}
function upsertSave(item){
 for(var i=0;i<saveItems.length;i++)if(samePath(saveItems[i].Path,item.Path))return saveItems[i];
 saveItems.unshift(item);renderSaveMenu();return item;
}
function selectSave(item){
 if(!item)return;
 if(performancePath&&!samePath(performancePath,item.Path||''))clearPerformanceState(false);
 if(creationPath&&!samePath(creationPath,item.Path||''))clearCreationState(true);
 currentPath=item.Path||'';
 setSaveDisplay(item.Name,saveMeta(item));
 document.getElementById('pathText').innerText=currentPath||'No file selected';
 closeSaveMenu();renderSaveMenu();
 applyGameLock(gameRunning);
}
function browseSave(){
 if(!ensureGameClosed()||operationBusy)return;
 var path=String(window.external.Browse());if(!path)return;
 var browsed=upsertSave({Path:path,Name:fileName(path),Modified:'BROWSED FILE',Size:'',UserFolder:''});
 selectSave(browsed);analyzeSelected();
}
function analyzeSelected(autoRefresh){
 if(!currentPath){showError('Choose a survival world first.');return;}
 if(!ensureGameClosed()||operationBusy)return;
 clearPerformanceState(false);
 busy(true,autoRefresh?'GAME CLOSED — REFRESHING':'DECODING WORLD STORAGE',
  autoRefresh?'Updating raid diagnostics and safe repair controls.':'Checking database integrity and stored raids. Loose items remain unscanned.');
 window.setTimeout(function(){
  if(!ensureGameClosed()){busy(false);return;}
  var data=parseResult(window.external.Analyze(currentPath));
  lastAnalysis=data;
  if(data.Success||data.GameRunning){
   gameRunning=!!data.GameRunning;
   renderGameBanner(gameRunning);
  }
  renderAnalysis(data);busy(false);
 },busyLeadDelay());
}
function scanDroppedItems(){
 if(!currentPath){showError('Choose and analyze a survival world first.');return;}
 if(!ensureGameClosed()||operationBusy)return;
 busy(true,'SCANNING LOOSE WORLD ITEMS','Decoding pickup storage, item values, icons, quantities, positions, and expiry timers.');
 window.setTimeout(function(){
  if(!ensureGameClosed()){busy(false);return;}
  var data=parseResult(window.external.ScanDroppedItems(currentPath));
  lastAnalysis=data;
  if(data.Success||data.GameRunning){
   gameRunning=!!data.GameRunning;
   renderGameBanner(gameRunning);
  }
  renderAnalysis(data);busy(false);
 },busyLeadDelay());
}
function clearPerformanceState(cancelRunning){
 if(performancePollTimer){window.clearTimeout(performancePollTimer);performancePollTimer=0;}
 if(cancelRunning&&performanceActive&&performanceOperationId){
  try{window.external.CancelPerformanceScan(performanceOperationId);}catch(ignore){}
 }
 if(performanceActive)operationBusy=false;
 performanceOperationId='';
 performanceStatus=null;
 performanceResult=null;
 performancePath='';
 performanceActive=false;
 performanceWorldFilter='all';
 performanceExplorerOpen=false;
 performanceExplorerPage=null;
 performanceExplorerWorldId=null;
 performanceExplorerOffset=0;
 performanceExportMessage='';
 performanceExportFailed=false;
 applyGameLock(gameRunning);
}
function beginPerformanceScan(){
 if(!currentPath||!lastAnalysis||!lastAnalysis.Success){
  showError('Choose and analyze a survival world first.');return;
 }
 if(!ensureGameClosed()||operationBusy)return;
 performancePath=currentPath;
 performanceActive=true;
 performanceWorldFilter='all';
 performanceExplorerOpen=false;
 performanceExplorerPage=null;
 performanceExplorerWorldId=null;
 performanceExplorerOffset=0;
 performanceExportMessage='';
 performanceExportFailed=false;
 operationBusy=true;
 performanceResult=null;
 performanceStatus={State:'queued',Terminal:false,CanCancel:true,
  Progress:{Stage:0,StageCount:6,StageLabel:'Queued',OverallPercent:0,
   Message:'Waiting for the scanner thread.'}};
 renderAnalysis(lastAnalysis);
 applyGameLock(gameRunning);
 var started;
 try{started=parseResult(window.external.BeginPerformanceScan(currentPath));}
 catch(e){started={Success:false,Error:e.message||'The performance scanner did not start.'};}
 if(!started.Success){
  performanceActive=false;operationBusy=false;
  performanceStatus={State:'failed',Terminal:true,CanCancel:false,
   Error:started.Error||'The performance scanner did not start.',
   Progress:{Stage:0,StageCount:6,StageLabel:'Could not start',OverallPercent:0,Message:''}};
  refreshPerformanceSection();applyGameLock(gameRunning);return;
 }
 performanceOperationId=started.OperationId||'';
 pollPerformanceScan();
}
function pollPerformanceScan(){
 if(!performanceActive||!performanceOperationId)return;
 var status;
 try{status=parseResult(window.external.GetPerformanceScanStatus(performanceOperationId));}
 catch(e){status={Success:false,Error:e.message||'The scanner status could not be read.',Terminal:true,State:'failed'};}
 if(!status.Success){
  if(mapToolPending&&mapToolPending.Tool==='performance')mapToolPending=null;
  performanceStatus={State:'failed',Terminal:true,CanCancel:false,
   Error:status.Error||'The scanner operation was lost.',
   Progress:(performanceStatus&&performanceStatus.Progress)||{Stage:0,StageCount:6,StageLabel:'Stopped',OverallPercent:0,Message:''}};
  performanceActive=false;operationBusy=false;
  refreshPerformanceSection();applyGameLock(gameRunning);return;
 }
 performanceStatus=status;
 if(status.Terminal){
  performanceActive=false;operationBusy=false;
  performanceResult=status.State==='completed'&&status.Result?status.Result:null;
  renderAnalysis(lastAnalysis);
  applyGameLock(gameRunning);
  finishMapTool('performance');
  return;
 }
 refreshPerformanceSection();
 applyGameLock(gameRunning);
 performancePollTimer=window.setTimeout(pollPerformanceScan,200);
}
function cancelPerformanceScan(){
 if(!performanceActive||!performanceOperationId)return;
 try{window.external.CancelPerformanceScan(performanceOperationId);}catch(ignore){}
 if(performanceStatus){
  performanceStatus.State='cancelling';
  performanceStatus.CanCancel=false;
  if(performanceStatus.Progress)performanceStatus.Progress.Message='Stopping safely after the current read.';
 }
 refreshPerformanceSection();
}
function refreshPerformanceSection(){
 var zone=document.getElementById('performanceZone');
 if(zone)zone.innerHTML=performanceSectionInner();
 updateScrollBar();
}
function performanceSection(data){
 return '<div class=""perf-zone"" id=""performanceZone"">'+performanceSectionInner(data)+'</div>';
}
function performanceSectionInner(){
 var state=performanceStatus?String(performanceStatus.State||'').toLowerCase():'idle';
 var body='',button='';
 if(performanceActive||state==='queued'||state==='running'||state==='cancelling'){
  var progress=performanceStatus&&performanceStatus.Progress?performanceStatus.Progress:{};
  var percent=Math.max(0,Math.min(100,Number(progress.OverallPercent)||0));
  var stage=Number(progress.Stage)||0,stageCount=Number(progress.StageCount)||6,stages='';
  var names=['LAYOUT','COUNTS','CELLS','WORLDS','RANKING','REPORT'];
  for(var i=1;i<=stageCount;i++){
   var cls=i<stage?' done':(i===stage?' current':'');
   stages+='<span class=""perf-stage'+cls+'"">'+esc(names[i-1]||('STAGE '+i))+'</span>';
  }
  body='<div class=""perf-progress-card""><div class=""perf-progress-top""><div class=""perf-progress-copy""><b>'+
   esc(progress.StageLabel||'Preparing scan')+'</b><span>'+esc(progress.Message||'Reading the selected save.')+'</span></div>'+
   '<strong class=""perf-progress-percent"">'+esc(percent)+'%</strong></div><div class=""perf-track""><div class=""perf-fill"" style=""width:'+
   esc(percent)+'%""></div></div><div class=""perf-stages"">'+stages+'</div><div class=""perf-cancel-row""><span>Read-only scan. Your save is never changed.</span>'+
   '<button type=""button"" class=""btn perf-cancel"" onclick=""cancelPerformanceScan()"" '+(state==='cancelling'||!performanceStatus.CanCancel?'disabled=""disabled""':'')+'>'+
   (state==='cancelling'?'CANCELLING...':'CANCEL SCAN')+'</button></div></div>';
 }else if(performanceResult&&performanceResult.Success){
  body=performanceResultBody(performanceResult);
  button='<button type=""button"" class=""btn"" id=""scanPerformanceBtn"" onclick=""beginPerformanceScan()"">SCAN AGAIN</button>';
 }else if(state==='failed'||state==='cancelled'){
  var title=state==='cancelled'?'SCAN CANCELLED':'SCAN DID NOT FINISH';
  var message=performanceStatus&&performanceStatus.Error?performanceStatus.Error:
   (state==='cancelled'?'No report was created. You can start again whenever you are ready.':'The performance report could not be created.');
  body='<div class=""perf-message '+(state==='failed'?'bad':'')+'""><b>'+esc(title)+'</b>'+esc(message)+'</div>';
  button='<button type=""button"" class=""btn btn-primary"" id=""scanPerformanceBtn"" onclick=""beginPerformanceScan()"">TRY AGAIN</button>';
 }else{
  body='<div class=""perf-message""><b>FIND WHERE THIS WORLD IS HEAVIEST</b>'+
   'Find unusually crowded 3-by-3 cell areas using supported local save records. Every result includes the evidence behind its severity.</div>';
  button='<button type=""button"" class=""btn btn-primary"" id=""scanPerformanceBtn"" onclick=""beginPerformanceScan()"" '+(operationBusy||gameRunning?'disabled=""disabled""':'')+'>SCAN PERFORMANCE</button>';
 }
 return '<div class=""perf-shell""><div class=""perf-head""><div class=""perf-title""><b>PERFORMANCE SCANNER</b>'+
  '<strong>WORLD DENSITY REPORT</strong><p>Read-only evidence from the selected survival database.</p></div>'+button+
  '</div><div class=""perf-body"">'+body+'</div></div>';
}
function performanceResultBody(result){
 var categories=result.Categories||[],worlds=result.Worlds||[],hotspots=result.Hotspots||[],maxCategory=1,html='';
 for(var i=0;i<categories.length;i++)maxCategory=Math.max(maxCategory,Number(categories[i].RecordCount)||0);
 html='<div class=""perf-summary"">'+performanceStat('WORLDS',result.WorldsScanned)+
  performanceStat('RECORDS',formatPerformanceNumber(result.TotalRecords))+
  performanceStat('POPULATED CELLS',formatPerformanceNumber(result.PopulatedCells))+
 performanceStat('POTENTIAL HOTSPOTS',formatPerformanceNumber(hotspots.length))+
 performanceStat('SCAN TIME',formatPerformanceDuration(result.DurationMilliseconds))+'</div>';
 html+=performanceReportTools();
 html+=performanceWorldFilters(worlds,hotspots)+performanceHotspotList(hotspots);
 html+=performanceExplorerPanel(result);
 html+='<div class=""perf-columns""><div class=""perf-column""><div class=""perf-subtitle"">SUPPORTED RECORD FAMILIES</div>';
 if(categories.length){
  for(var c=0;c<categories.length;c++){
   var category=categories[c],width=Math.max(2,Math.round((Number(category.RecordCount)||0)*100/maxCategory));
   html+='<div class=""perf-category""><div class=""perf-category-copy""><b>'+esc(category.DisplayName||category.Key||'Records')+
    '</b><span>'+esc(formatPerformanceBytes(category.PayloadBytes))+' stored</span><div class=""perf-category-bar""><i style=""width:'+
    esc(width)+'%""></i></div></div><strong class=""perf-category-value"">'+esc(formatPerformanceNumber(category.RecordCount))+'</strong></div>';
  }
 }else html+='<div class=""perf-message"">No supported record families were present.</div>';
 html+='</div><div class=""perf-column""><div class=""perf-subtitle"">WORLD TOTALS</div>';
 if(worlds.length){
  for(var w=0;w<worlds.length;w++){
   var world=worlds[w];
   html+='<div class=""perf-world""><div><b>'+esc(world.WorldName||('World '+world.WorldId))+'</b><span>'+
    esc(formatPerformanceNumber(world.PopulatedCells))+' populated cells &middot; '+esc(formatPerformanceBytes(world.TotalPayloadBytes))+
    '</span></div><strong>'+esc(formatPerformanceNumber(world.TotalRecords))+'</strong></div>';
  }
 }else html+='<div class=""perf-message"">No supported world records were present.</div>';
 html+='</div></div>';
 if(Number(result.UnsupportedTableCount)>0){
  var unsupported=result.UnsupportedTables||[],names=[];
  for(var u=0;u<unsupported.length;u++)names.push(esc(unsupported[u]));
  html+='<div class=""perf-limit""><b>PARTIAL SCHEMA COVERAGE:</b> '+esc(formatPerformanceNumber(result.UnsupportedTableCount))+
   ' unrecognized or not-yet-supported table(s) were safely excluded.'+
   (names.length?' Seen locally: '+names.join(', ')+'.':'')+'</div>';
 }
 html+='<div class=""perf-limit""><b>WHAT THIS PROVES:</b> the report measures supported save-record density and payload size. '+
  'It does not measure FPS, physics time, or guarantee that changing an area will improve performance. Coverage: '+
  esc(formatPerformancePercent(Number(result.Coverage||0)*100))+' of considered records were decoded by the current allowlist.</div>';
 return html;
}
function performanceReportTools(){
 var status=performanceExportMessage?'<span class=""perf-tool-status'+(performanceExportFailed?' bad':'')+'"">'+esc(performanceExportMessage)+'</span>':'';
 return '<div class=""perf-report-tools""><div class=""perf-tool-copy""><b>LOCAL REPORT TOOLS</b>'+
  '<span>Export a privacy-safe JSON summary or inspect paged aggregate cells. No save path or raw payload is included.</span>'+status+'</div>'+
  '<div class=""perf-tool-actions""><button type=""button"" class=""btn perf-export"" onclick=""exportPerformanceReport()"">EXPORT JSON</button>'+
  '<button type=""button"" class=""btn perf-explore"" onclick=""togglePerformanceExplorer()"">'+
  (performanceExplorerOpen?'CLOSE CELLS':'EXPLORE CELLS')+'</button></div></div>';
}
function exportPerformanceReport(){
 if(!performanceOperationId||!performanceResult)return;
 var result;
 try{result=parseResult(window.external.ExportPerformanceReport(performanceOperationId));}
 catch(e){result={Success:false,Error:e.message||'The report could not be exported.'};}
 if(result.Cancelled)return;
 performanceExportFailed=!result.Success;
 performanceExportMessage=result.Success
  ?'Saved '+String(result.FileName||'the performance report')+'.'
  :(result.Error||'The performance report could not be saved.');
 refreshPerformanceSection();
}
function togglePerformanceExplorer(){
 if(performanceExplorerOpen){
  performanceExplorerOpen=false;performanceExplorerPage=null;refreshPerformanceSection();return;
 }
 if(!performanceResult||!performanceOperationId)return;
 var worlds=performanceResult.Worlds||[],worldId=null;
 if(performanceWorldFilter!=='all')worldId=Number(performanceWorldFilter);
 if(worldId===null||isNaN(worldId)){
  for(var i=0;i<worlds.length;i++)if(Number(worlds[i].PopulatedCells)>0){worldId=Number(worlds[i].WorldId);break;}
 }
 performanceExplorerOpen=true;
 if(worldId===null||isNaN(worldId)){
  performanceExplorerPage={Success:false,Error:'No populated supported cells are available.',Cells:[]};
  refreshPerformanceSection();return;
 }
 loadPerformanceCells(worldId,0);
}
function loadPerformanceCells(worldId,offset){
 if(!performanceOperationId)return;
 performanceExplorerWorldId=Number(worldId);
 performanceExplorerOffset=Math.max(0,Number(offset)||0);
 var page;
 try{
  page=parseResult(window.external.GetPerformanceWorldCells(
   performanceOperationId,performanceExplorerWorldId,performanceExplorerOffset,performanceExplorerLimit));
 }catch(e){page={Success:false,Error:e.message||'The cell page could not be loaded.',Cells:[]};}
 performanceExplorerPage=page;
 refreshPerformanceSection();
}
function performanceExplorerPanel(result){
 if(!performanceExplorerOpen)return '';
 var worlds=result.Worlds||[],page=performanceExplorerPage||{},cells=page.Cells||[],worldButtons='',rows='';
 for(var i=0;i<worlds.length;i++){
  if(Number(worlds[i].PopulatedCells)<=0)continue;
  var worldId=Number(worlds[i].WorldId)||0,active=worldId===Number(performanceExplorerWorldId);
  worldButtons+='<button type=""button"" class=""perf-explorer-world'+(active?' active':'')+'"" onclick=""loadPerformanceCells('+esc(worldId)+',0)"">'+
   esc(worlds[i].WorldName||('World '+worldId))+' &middot; '+esc(formatPerformanceNumber(worlds[i].PopulatedCells))+'</button>';
 }
 if(!page.Success){
  rows='<div class=""perf-message bad""><b>CELL DATA UNAVAILABLE</b>'+esc(page.Error||'The aggregated cells could not be loaded.')+'</div>';
 }else if(!cells.length){
  rows='<div class=""perf-message""><b>NO CELLS ON THIS PAGE</b>This world has no supported aggregate cells at the requested offset.</div>';
 }else{
  for(var c=0;c<cells.length;c++)rows+=performanceCellRow(cells[c]);
 }
 var start=Number(page.TotalCells)>0?Number(page.Offset)+1:0,end=Math.min(Number(page.TotalCells)||0,(Number(page.Offset)||0)+cells.length);
 var previous=Math.max(0,(Number(page.Offset)||0)-(Number(page.Limit)||performanceExplorerLimit));
 var next=(Number(page.Offset)||0)+(Number(page.Limit)||performanceExplorerLimit);
 return '<div class=""perf-explorer"" role=""region"" aria-label=""Aggregated world cell explorer""><div class=""perf-explorer-head"">'+
  '<div><b>AGGREGATED CELL EXPLORER</b><span>Local, read-only pages from scanner version '+esc(result.ScanVersion)+'. Each row combines proven records in one cell.</span></div>'+
  '<button type=""button"" class=""btn perf-explore"" onclick=""togglePerformanceExplorer()"">CLOSE</button></div>'+
  '<div class=""perf-explorer-worlds"">'+worldButtons+'</div><div class=""perf-cell-list"">'+rows+'</div>'+
  '<div class=""perf-explorer-page""><span>SHOWING '+esc(start)+'&ndash;'+esc(end)+' OF '+esc(formatPerformanceNumber(page.TotalCells||0))+
  ' CELLS &middot; ORDERED BY CELL COORDINATES</span><div><button type=""button"" class=""btn"" onclick=""loadPerformanceCells('+esc(Number(performanceExplorerWorldId)||0)+','+esc(previous)+')"" '+
  ((Number(page.Offset)||0)<=0?'disabled=""disabled""':'')+'>PREVIOUS</button><button type=""button"" class=""btn"" onclick=""loadPerformanceCells('+
  esc(Number(performanceExplorerWorldId)||0)+','+esc(next)+')"" '+(!page.HasMore?'disabled=""disabled""':'')+'>NEXT</button></div></div></div>';
}
function performanceCellRow(cell){
 var categories=cell.Categories||[],parts=[];
 for(var i=0;i<categories.length;i++)parts.push(String(categories[i].DisplayName||categories[i].Key||'Records')+' '+formatPerformanceNumber(categories[i].RecordCount));
 return '<div class=""perf-cell""><div class=""perf-cell-coordinate""><b>CELL '+esc(cell.CellX)+', '+esc(cell.CellY)+'</b><span>WORLD CENTER X '+
  esc(Number(cell.ApproximateCenterX||0).toFixed(1))+' &middot; Y '+esc(Number(cell.ApproximateCenterY||0).toFixed(1))+'</span></div>'+
  '<div class=""perf-cell-metric""><b>'+esc(formatPerformanceNumber(cell.TotalRecords))+'</b><span>SUPPORTED RECORDS</span></div>'+
  '<div class=""perf-cell-metric""><b>'+esc(formatPerformanceBytes(cell.TotalPayloadBytes))+'</b><span>STORED PAYLOAD</span></div>'+
  '<div class=""perf-cell-categories""><b>'+esc(parts.join(' / ')||'No decoded categories')+'</b><span>AGGREGATED CATEGORY BREAKDOWN</span></div></div>';
}
function performanceWorldFilters(worlds,hotspots){
 var html='<div class=""perf-filters"" role=""group"" aria-label=""Filter performance hotspots by world""><span class=""perf-filter-label"">SHOW WORLD</span>'+
  '<button type=""button"" class=""perf-filter'+(performanceWorldFilter==='all'?' active':'')+'"" aria-pressed=""'+
  (performanceWorldFilter==='all')+'"" onclick=""selectPerformanceWorld(&quot;all&quot;)"">ALL ('+esc(hotspots.length)+')</button>';
 for(var i=0;i<worlds.length;i++){
  var world=worlds[i],count=Number(world.HotspotCount)||0;
  var key=String(world.WorldId),active=performanceWorldFilter===key;
  html+='<button type=""button"" class=""perf-filter'+(active?' active':'')+'"" aria-pressed=""'+active+
   '"" onclick=""selectPerformanceWorld('+esc(Number(world.WorldId)||0)+')"">'+
   esc(world.WorldName||('World '+world.WorldId))+' ('+esc(count)+')</button>';
 }
 return html+'</div>';
}
function selectPerformanceWorld(worldId){
 performanceWorldFilter=worldId==='all'?'all':String(worldId);
 refreshPerformanceSection();
}
function performanceHotspotList(hotspots){
 var html='<div class=""perf-hotspot-list"" role=""region"" aria-label=""Ranked potential performance hotspots"">',shown=0;
 for(var i=0;i<hotspots.length;i++){
  var hotspot=hotspots[i];
  if(performanceWorldFilter!=='all'&&String(hotspot.WorldId)!==performanceWorldFilter)continue;
  html+=performanceHotspotCard(hotspot);shown++;
 }
 if(!shown){
  html+='<div class=""perf-hotspot-empty""><b>NO UNUSUALLY DENSE SAVED AREAS WERE FOUND</b>'+
   (performanceWorldFilter==='all'
    ?'The supported records did not pass the conservative evidence floor.'
    :'This world has no ranked hotspot in the current report.')+'</div>';
 }
 return html+'</div>';
}
function performanceHotspotCard(hotspot){
 var severity=String(hotspot.Severity||'NOTABLE').toUpperCase(),severityClass=severity==='VERY HEAVY'?'very-heavy':(severity==='HEAVY'?'heavy':'notable');
 var center=hotspot.ApproximateCenter||{},evidence=hotspot.Evidence||[],categories=hotspot.Categories||[],evidenceHtml='',categoryHtml='';
 for(var i=0;i<evidence.length;i++){
 evidenceHtml+='<div class=""perf-evidence-item""><div><b>'+esc(evidence[i].Label||'Measured evidence')+
   '</b><span>'+esc(evidence[i].Explanation||'')+'</span><em>'+esc(performanceEvidenceMeasure(evidence[i]))+'</em></div></div>';
 }
 for(var c=0;c<categories.length;c++){
  var category=categories[c],share=Number(hotspot.TotalRecords)>0?Math.round(Number(category.RecordCount||0)*100/Number(hotspot.TotalRecords)):0;
  categoryHtml+='<div class=""perf-hotspot-category""><b>'+esc(category.DisplayName||category.Key||'Supported records')+
   ' &middot; '+esc(formatPerformanceNumber(category.RecordCount))+'</b><span>'+esc(formatPerformanceBytes(category.PayloadBytes))+
   ' across this neighborhood</span><div class=""perf-hotspot-category-line""><i style=""width:'+esc(Math.max(2,Math.min(100,share)))+'%""></i></div></div>';
 }
 var comparison=Math.max(0,Math.min(99.9,(Number(hotspot.Percentile)||0)-0.1));
 var delay=Math.min(12,Math.max(0,(Number(hotspot.Rank)||1)-1))*35;
 return '<article class=""perf-hotspot '+severityClass+'"" style=""animation-delay:'+esc(delay)+'ms"">'+
  '<div class=""perf-hotspot-head""><div class=""perf-rank""><span>#'+esc(hotspot.Rank)+'</span></div>'+
  '<div class=""perf-hotspot-title""><b>'+esc(hotspot.WorldName||('World '+hotspot.WorldId))+' &middot; CELL '+
  esc(hotspot.CellX)+', '+esc(hotspot.CellY)+'</b><span>WORLD RANK #'+esc(hotspot.WorldRank)+' &middot; CENTERED 3&times;3 NEIGHBORHOOD</span></div>'+
  '<span class=""perf-severity '+severityClass+'"">'+esc(severity)+'</span><span class=""perf-confidence"">'+esc(hotspot.Confidence||'RAW DATA ONLY')+' CONFIDENCE</span></div>'+
  '<div class=""perf-hotspot-body""><div class=""perf-hotspot-metrics"">'+
  performanceHotspotMetric('NEIGHBORHOOD RECORDS',formatPerformanceNumber(hotspot.NeighborhoodRecords||hotspot.TotalRecords),'')+
  performanceHotspotMetric('STORED PAYLOAD',formatPerformanceBytes(hotspot.NeighborhoodPayloadBytes||hotspot.TotalPayloadBytes),'')+
  performanceHotspotMetric('CENTER CELL RECORDS',formatPerformanceNumber(hotspot.CenterRecords),'')+
  performanceHotspotMetric('CELL COORDINATES',hotspot.CellX+', '+hotspot.CellY,'coordinate')+
  performanceHotspotMetric('APPROX. WORLD CENTER','X '+Number(center.X||0).toFixed(1)+'  Y '+Number(center.Y||0).toFixed(1),'coordinate')+
  '</div><div class=""perf-hotspot-compare""><b>WORLD COMPARISON:</b> Heavier than '+esc(comparison.toFixed(1))+
  '% of populated cells in this world using separately ranked record and byte totals.</div>'+
  '<div class=""perf-evidence"">'+evidenceHtml+'</div><div class=""perf-hotspot-foot"">'+
  (categoryHtml||'<div class=""perf-hotspot-category""><b>RAW COUNTS ONLY</b><span>No decoded category breakdown is available.</span></div>')+
  '<button type=""button"" class=""btn perf-copy"" id=""perfCopy'+esc(hotspot.Rank)+'"" onclick=""copyHotspotCoordinates('+esc(hotspot.Rank)+')"">COPY WORLD CENTER</button>'+
  '</div></div></article>';
}
function performanceEvidenceMeasure(evidence){
 var key=String(evidence.Key||''),observed=Number(evidence.ObservedValue)||0,threshold=Number(evidence.ComparisonValue)||0;
 if(key==='world-percentile')return 'MEASURED '+(observed/100).toFixed(1)+'%  /  FLOOR '+(threshold/100).toFixed(1)+'%';
 if(key==='stored-payload')return 'MEASURED '+formatPerformanceBytes(observed)+'  /  FLOOR '+formatPerformanceBytes(threshold);
 return 'MEASURED '+formatPerformanceNumber(observed)+'  /  FLOOR '+formatPerformanceNumber(threshold);
}
function performanceHotspotMetric(label,value,cls){
 return '<div class=""perf-hotspot-metric '+esc(cls||'')+'""><b>'+esc(label)+'</b><strong>'+esc(value)+'</strong></div>';
}
function copyHotspotCoordinates(rank){
 if(!performanceResult||!performanceResult.Hotspots)return;
 var hotspots=performanceResult.Hotspots,hotspot=null;
 for(var i=0;i<hotspots.length;i++)if(Number(hotspots[i].Rank)===Number(rank)){hotspot=hotspots[i];break;}
 if(!hotspot||!hotspot.ApproximateCenter)return;
 var center=hotspot.ApproximateCenter;
 var text=Number(center.X||0).toFixed(1)+', '+Number(center.Y||0).toFixed(1);
 var copied=false;
 try{copied=!!window.external.CopyText(text);}catch(ignore){}
 var button=document.getElementById('perfCopy'+rank);
 if(button){
  button.innerText=copied?'COPIED WORLD CENTER':'COPY FAILED';
  button.className='btn perf-copy'+(copied?' copied':'');
  window.setTimeout(function(){
   var current=document.getElementById('perfCopy'+rank);
   if(current){current.innerText='COPY WORLD CENTER';current.className='btn perf-copy';}
  },1600);
 }
}
function formatPerformancePercent(value){
 var numeric=Number(value)||0;
 return numeric.toFixed(numeric>=99.95?0:1)+'%';
}
function performanceStat(label,value){
 return '<div class=""perf-stat""><b>'+esc(label)+'</b><strong>'+esc(value===null||typeof value==='undefined'?'0':value)+'</strong></div>';
}
function formatPerformanceNumber(value){
 var numberValue=Number(value)||0;
 return String(Math.round(numberValue)).replace(/\B(?=(\d{3})+(?!\d))/g,',');
}
function formatPerformanceBytes(value){
 var bytes=Number(value)||0;
 if(bytes>=1073741824)return (bytes/1073741824).toFixed(1)+' GB';
 if(bytes>=1048576)return (bytes/1048576).toFixed(1)+' MB';
 if(bytes>=1024)return (bytes/1024).toFixed(1)+' KB';
 return Math.round(bytes)+' B';
}
function formatPerformanceDuration(milliseconds){
 var seconds=(Number(milliseconds)||0)/1000;
 return seconds<1?Math.max(1,Math.round(Number(milliseconds)||0))+' MS':seconds.toFixed(seconds<10?1:0)+' S';
}
function showError(message){
 document.getElementById('result').innerHTML='<div class=""banner banner-error""><b>DIAGNOSTIC FAILED.</b> '+esc(message)+'</div>';
 updateScrollBar();
}
function number(value){return value===null||typeof value==='undefined'?'—':String(value);}
function pos(center){
 if(!center)return 'NOT STORED';
 return Number(center.X).toFixed(1)+', '+Number(center.Y).toFixed(1)+', '+Number(center.Z).toFixed(1);
}
function renderAnalysis(data){
 if(!data.Success){showError(data.Error||'Unknown error');return;}
 var statusOk=String(data.DatabaseStatus).toLowerCase()==='ok',html='';
 if(data.Warnings){for(var w=0;w<data.Warnings.length;w++)html+='<div class=""banner banner-warn"">'+esc(data.Warnings[w])+'</div>';}
 html+='<div class=""stats"">'+
  stat('DATABASE',statusOk?'HEALTHY':data.DatabaseStatus,statusOk?'ok':'bad',true)+
  stat('SAVE VERSION',number(data.SaveVersion),'',false)+
  stat('GAME TICK',number(data.GameTick),'',false)+
  stat('STORED RAIDS',number(data.RaidCount),data.RaidCount?'accent':'ok',false)+
  stat('ORPHANED CROPS',number(data.OrphanedRaidCropCount||0),data.OrphanedRaidCropCount?'bad':'ok',false)+
  stat('LOOSE DROPS',data.DroppedItemsScanned?number(data.DroppedItemCount):'NOT SCANNED',data.DroppedItemsScanned?(data.DroppedItemCount?'accent':'ok'):'',true)+
  stat('WORLD SIZE',data.Size,'',true)+'</div>';
 if(data.Raids&&data.Raids.length){
  for(var i=0;i<data.Raids.length;i++)html+=raidCard(data.Raids[i]);
 }else{
  html+='<div class=""empty""><div class=""diamond""><span>&#10003;</span></div><h4>RAID STORAGE CLEAR</h4><p>No persisted raid-manager entries were found in this world.</p></div>';
 }
 html+=worldMapSection(data);
 html+=creationCleanerSection(data);
 html+=droppedItemsSection(data);
 html+=performanceSection(data);
  var orphaned=Number(data.OrphanedRaidCropCount||0);
  html+='<div class=""repair-bar"" id=""repairActionsBar""><p><b>BACKUP-FIRST RECOVERY</b><br/>Resolve stored raids without stranding crop growth, or repair crops left waiting by an older clear. ScrapLab verifies a backup before either repair.</p>'+
   '<div class=""repair-actions"">'+
   '<button class=""btn btn-primary"" id=""repairOrphanedCropsBtn"" '+(data.CanRepairOrphanedCrops&&!operationBusy?'':'disabled=""disabled""')+
   ' onclick=""repairOrphanedCrops()"">REPAIR ORPHANED CROPS'+(orphaned?' ('+esc(orphaned)+')':'')+'</button>'+
   '<button class=""btn btn-danger"" id=""clearAllBtn"" '+(data.CanClear&&!operationBusy?'':'disabled=""disabled""')+
   ' onclick=""clearRaids()"">RESOLVE &amp; CLEAR RAIDS</button></div></div>';
 document.getElementById('result').innerHTML=html;
 updateScrollBar();
}
function stat(label,value,cls,small){
 return '<div class=""stat""><div class=""label"">'+esc(label)+'</div><div class=""value '+(small?'small ':'')+esc(cls||'')+'"">'+esc(value)+'</div></div>';
}
function worldMapSection(data){
 var selected=currentPath?String(currentPath).split(/[/\\]/).pop().replace(/\.db$/i,''):'PHASE 1 FIXTURE';
 return '<div class=""world-map-station"" id=""worldMapStation""><div class=""world-map-card""><div class=""world-map-mark""><span>M</span></div><div class=""world-map-copy""><b>SURVIVAL CARTOGRAPHY LAB</b><strong>INTERACTIVE WORLD MAP</strong><p>Explore terrain, builds and tunnels in this save. Open the map and press W to switch worlds.</p><div class=""world-map-tags""><span>'+esc(selected)+'</span><span>SAVED WORLDS</span><span>NO GAME EXPORT</span><span>WEBVIEW2 + BROWSER</span></div></div><div class=""world-map-action""><button type=""button"" class=""btn btn-primary"" onclick=""openWorldMap()"">OPEN WORLD MAP</button><small>GAME MUST BE CLOSED · READ-ONLY</small></div></div></div>';
}
var mapToolPending=null;
function openMapTool(raw){
 var request;try{request=JSON.parse(raw);}catch(e){return false;}
 if(!request||!currentPath||String(request.Path).toLowerCase()!==String(currentPath).toLowerCase()||operationBusy||!ensureGameClosed())return false;
 mapToolPending=request;
 if(request.Tool==='cleaner'){beginCreationScan();if(!creationActive){mapToolPending=null;return false;}}
 else if(request.Tool==='performance'){beginPerformanceScan();if(!performanceActive){mapToolPending=null;return false;}}
 else{mapToolPending=null;return false;}
 var destination=document.getElementById(request.Tool==='cleaner'?'creationCleanerStation':'performanceZone');if(destination)destination.scrollIntoView();
 return true;
}
function finishMapTool(tool){
 var request=mapToolPending;if(!request||request.Tool!==tool)return;mapToolPending=null;
 var valid=false;try{valid=window.external.ValidateMapHandoffSource(request.Path,request.Fingerprint);}catch(ignore){}
 if(!valid){showUpdateToast('MAP SELECTION EXPIRED','The save changed. Reopen the map and select the object again.','bad',7000);return;}
 if(tool==='cleaner'){
  if(!creationSummary||creationSummary.Fingerprint!==request.Fingerprint){showUpdateToast('CREATION UNAVAILABLE','The selected map snapshot could not be verified.','bad',7000);return;}
  creationSelected={};creationSelectedCount=0;creationContainsUuid='';
  document.getElementById('creationSearch').value='id:'+request.CreationKey;
  var numeric=['creationMinBlocks','creationBelowBlocks','creationMinParts','creationBelowParts','creationMaxBodies','creationMaxJoints'];
  for(var n=0;n<numeric.length;n++)document.getElementById(numeric[n]).value='';
  document.getElementById('creationFamily').value='ALL';document.getElementById('creationClass').value='ALL';document.getElementById('creationPhysical').value='ALL';document.getElementById('creationStorage').value='-1';document.getElementById('creationUnknown').checked=false;
  document.getElementById('creationWorld').value='0';document.getElementById('creationProtected').checked=true;
  openCreationCleaner();inspectCreation(encodeURIComponent(request.CreationKey));
  if(!creationDetail)showUpdateToast('CREATION UNAVAILABLE','That exact creation is no longer present.','bad',7000);
 }else if(performanceResult){
  var cell=null;try{cell=parseResult(window.external.GetPerformanceMapCell(performanceOperationId,request.WorldId||1,request.CellX,request.CellY));}catch(ignore){}
  var panel=document.getElementById('performanceZone');
  if(panel){var old=document.getElementById('mapPerformanceContext');if(old)old.parentNode.removeChild(old);var context=document.createElement('div');context.id='mapPerformanceContext';context.className='perf-message';context.innerHTML='<b>MAP SELECTION · WORLD '+esc(request.WorldId||1)+' · CELL '+esc(request.CellX)+', '+esc(request.CellY)+'</b><p>These totals describe the saved cell. A creation’s rendering cost is measured separately.</p>'+(cell?performanceCellRow(cell):'<p>No supported saved records were decoded for this cell.</p>');panel.insertBefore(context,panel.firstChild);context.scrollIntoView();}
 }
}
function openWorldMap(){
 try{if(!window.external.OpenWorldMap(currentPath||''))showError('The World Map window could not be opened. Rebuild or reinstall the complete ScrapLab bundle.');}
 catch(e){showError(e.message||'The World Map window could not be opened.');}
}
function creationCleanerSection(){
 var state=creationStatus?String(creationStatus.State||'').toLowerCase():'idle';
 var html='<div class=""creation-station"" id=""creationCleanerStation""><div class=""creation-station-card""><div class=""creation-station-mark""><span>C</span></div><div class=""creation-station-copy""><b>OFFLINE CONSTRUCTION AUDIT</b><strong>WORLD CREATION CLEANER</strong>';
 if(creationActive||state==='queued'||state==='running'||state==='cancelling'){
  var progress=creationStatus&&creationStatus.Progress?creationStatus.Progress:{};
  var percent=Math.max(0,Math.min(100,Number(progress.OverallPercent)||0));
  html+='<p>'+esc(progress.Message||'Reading physical creation records.')+'</p><div class=""creation-progress""><div class=""creation-progress-head""><span>'+esc(progress.StageLabel||'SCANNING')+'</span><b>'+esc(percent)+'%</b></div><div class=""creation-progress-track""><div class=""creation-progress-fill"" style=""width:'+percent+'%""></div></div></div></div><div class=""creation-station-actions""><button type=""button"" class=""btn"" onclick=""cancelCreationScan()"" '+(creationStatus&&creationStatus.CanCancel?'':'disabled=""disabled""')+'>CANCEL SCAN</button></div>';
 }else if(creationSummary){
  html+='<p>Physical creations and registered environment objects are indexed across '+esc(creationSummary.WorldCount)+' stored worlds. Progression systems remain permanently locked.</p><div class=""creation-station-counts"">'+creationStationCount(creationSummary.LikelyCreations+creationSummary.AnchoredCreations,'PLAYER CANDIDATES')+creationStationCount(creationSummary.SalvageObjects,'SALVAGE & DEBRIS')+creationStationCount(creationSummary.EnvironmentObjects,'ENVIRONMENT')+creationStationCount(creationSummary.ProtectedCreations,'PROTECTED SYSTEMS')+creationStationCount(formatCreationNumber(creationSummary.TotalBlocks),'BLOCKS')+creationStationCount(formatCreationNumber(creationSummary.TotalParts),'PLACED PARTS')+'</div></div><div class=""creation-station-actions""><button type=""button"" class=""btn btn-primary"" onclick=""openCreationCleaner()"">OPEN CLEANER</button><button type=""button"" class=""btn"" onclick=""beginCreationScan()"">RESCAN</button></div>';
 }else{
  var error=creationStatus&&creationStatus.Error?creationStatus.Error:'';
  html+='<p>'+(error?'<span class=""bad"">'+esc(error)+'</span>':'Inspect player-built creations and loose physical parts without mixing them with dropped inventory pickups.')+'</p></div><div class=""creation-station-actions""><button type=""button"" class=""btn btn-primary"" id=""scanCreationsBtn"" onclick=""beginCreationScan()"" '+(operationBusy||gameRunning?'disabled=""disabled""':'')+'>SCAN CREATIONS</button></div>';
 }
 return html+'</div></div>';
}
function creationStationCount(value,label){return '<div class=""creation-station-count""><b>'+esc(value)+'</b><span>'+esc(label)+'</span></div>';}
function formatCreationNumber(value){var n=Number(value)||0;return n.toLocaleString?n.toLocaleString():String(n);}
function clearCreationState(cancelRunning){
 if(creationPollTimer){window.clearTimeout(creationPollTimer);creationPollTimer=0;}
 if(creationFetchTimer){window.clearTimeout(creationFetchTimer);creationFetchTimer=0;}
 if(creationFilterTimer){window.clearTimeout(creationFilterTimer);creationFilterTimer=0;}
 if(cancelRunning&&creationActive&&creationOperationId){try{window.external.CancelCreationScan(creationOperationId);}catch(ignore){}}
 if(creationActive)operationBusy=false;
 creationOperationId='';creationStatus=null;creationSummary=null;creationPath='';creationActive=false;creationPage=null;creationPageOffset=0;creationSelected={};creationSelectedCount=0;creationDetail=null;creationDetailKey='';creationContainsUuid='';creationCleanupPreview=null;
 closeCreationCleaner();applyGameLock(gameRunning);
}
function beginCreationScan(){
 if(!currentPath||!lastAnalysis||!lastAnalysis.Success){showError('Choose and analyze a survival world first.');return;}
 if(!ensureGameClosed()||operationBusy)return;
 creationPath=currentPath;creationActive=true;creationSummary=null;creationPage=null;creationSelected={};creationSelectedCount=0;creationDetail=null;creationDetailKey='';operationBusy=true;
 creationStatus={State:'queued',Terminal:false,CanCancel:true,Progress:{Stage:0,StageCount:7,StageLabel:'QUEUED',OverallPercent:0,Message:'Waiting for the scanner thread.'}};
 renderAnalysis(lastAnalysis);applyGameLock(gameRunning);
 var started;try{started=parseResult(window.external.BeginCreationScan(currentPath));}catch(e){started={Success:false,Error:e.message||'The creation scanner did not start.'};}
 if(!started.Success){creationActive=false;operationBusy=false;creationStatus={State:'failed',Terminal:true,Error:started.Error||'The creation scanner did not start.'};renderAnalysis(lastAnalysis);applyGameLock(gameRunning);return;}
 creationOperationId=started.OperationId||'';pollCreationScan();
}
function pollCreationScan(){
 if(!creationActive||!creationOperationId)return;
 var status;try{status=parseResult(window.external.GetCreationScanStatus(creationOperationId));}catch(e){status={Success:false,Terminal:true,State:'failed',Error:e.message};}
 if(!status.Success){if(mapToolPending&&mapToolPending.Tool==='cleaner')mapToolPending=null;creationActive=false;operationBusy=false;creationStatus={State:'failed',Terminal:true,Error:status.Error||'The creation scan was lost.'};renderAnalysis(lastAnalysis);applyGameLock(gameRunning);return;}
 creationStatus=status;
 if(status.Terminal){creationActive=false;operationBusy=false;creationSummary=status.State==='completed'?status.Result:null;renderAnalysis(lastAnalysis);applyGameLock(gameRunning);finishMapTool('cleaner');if(creationSummary&&creationReopenAfterScan){creationReopenAfterScan=false;openCreationCleaner();}return;}
 var station=document.getElementById('creationCleanerStation');if(station)station.outerHTML=creationCleanerSection();
 creationPollTimer=window.setTimeout(pollCreationScan,180);
}
function cancelCreationScan(){if(!creationActive||!creationOperationId)return;try{window.external.CancelCreationScan(creationOperationId);}catch(ignore){}if(creationStatus){creationStatus.State='cancelling';creationStatus.CanCancel=false;}renderAnalysis(lastAnalysis);}
function openCreationCleaner(){
 if(!creationSummary||!creationOperationId)return;
 closeSaveMenu();document.getElementById('creationLayer').className='creation-layer show';
 document.getElementById('creationPageSave').innerText=creationSummary.SaveName||fileName(creationPath);
 document.getElementById('creationPageStatus').innerText=formatCreationNumber(creationSummary.TotalCreations)+' WORLD OBJECTS · '+formatCreationNumber(creationSummary.WorldCount)+' WORLDS';
 populateCreationWorlds();loadCreationPage(true);scheduleMachineryScrollbars();window.setTimeout(scheduleMachineryScrollbars,250);
}
function closeCreationCleaner(){var layer=document.getElementById('creationLayer');if(layer)layer.className='creation-layer';closeCreationCleanupReview();scheduleMachineryScrollbars();}
function populateCreationWorlds(){
 var select=document.getElementById('creationWorld'),current=select.value||'0',html='<option value=""0"">ALL WORLDS</option>',worlds=creationSummary&&creationSummary.Worlds?creationSummary.Worlds:[];
 for(var i=0;i<worlds.length;i++)html+='<option value=""'+esc(worlds[i].WorldId)+'"">'+esc(worlds[i].Name)+' ('+esc(worlds[i].CreationCount)+')</option>';
 select.innerHTML=html;select.value=current;
}
function toggleCreationFilters(){creationFiltersOpen=!creationFiltersOpen;document.getElementById('creationAdvanced').className='creation-advanced'+(creationFiltersOpen?' show':'');document.getElementById('creationWork').className='creation-work'+(creationFiltersOpen?' filters-open':'');document.getElementById('creationFilterToggle').className='creation-filter-toggle'+(creationFiltersOpen?' active':'');scheduleMachineryScrollbars();}
function creationNumberInput(id){var value=String(document.getElementById(id).value||'').replace(/[^0-9]/g,'');return value===''?-1:Number(value);}
function readCreationQuery(){
 var belowBlocks=creationNumberInput('creationBelowBlocks'),belowParts=creationNumberInput('creationBelowParts');
 return {Search:document.getElementById('creationSearch').value||'',WorldId:Number(document.getElementById('creationWorld').value)||0,ObjectFamily:document.getElementById('creationFamily').value||'ALL',Classification:document.getElementById('creationClass').value||'ALL',PhysicalState:document.getElementById('creationPhysical').value||'ALL',LooseOnly:false,ShowProtected:!!document.getElementById('creationProtected').checked,MinBlocks:creationNumberInput('creationMinBlocks'),MaxBlocks:belowBlocks<0?-1:Math.max(-1,belowBlocks-1),MinParts:creationNumberInput('creationMinParts'),MaxParts:belowParts<0?-1:Math.max(-1,belowParts-1),MinBodies:-1,MaxBodies:creationNumberInput('creationMaxBodies'),MinJoints:-1,MaxJoints:creationNumberInput('creationMaxJoints'),StorageMode:Number(document.getElementById('creationStorage').value),UnknownMode:document.getElementById('creationUnknown').checked?1:-1,ContainsUuid:creationContainsUuid,Sort:document.getElementById('creationSort').value||'relevance'};
}
function queueCreationFilter(){creationContainsUuid='';document.getElementById('creationSearch').placeholder='SEARCH CREATIONS, ITEMS, OR UUIDS...';if(creationFilterTimer)window.clearTimeout(creationFilterTimer);creationFilterTimer=window.setTimeout(creationFiltersChanged,160);}
function creationFiltersChanged(){creationPageOffset=0;var pane=document.getElementById('creationResultScroll');if(pane)pane.scrollTop=0;loadCreationPage(true);}
function loadCreationPage(force){
 if(!creationOperationId)return;var pane=document.getElementById('creationResultScroll');var top=pane?pane.scrollTop:0;var desired=Math.max(0,Math.floor(top/creationRowHeight)-8);if(!force&&creationPage&&desired>=creationPage.Offset+8&&desired+32<creationPage.Offset+creationPage.Items.length)return;
 try{creationPage=parseResult(window.external.GetCreationPage(creationOperationId,JSON.stringify(readCreationQuery()),desired,creationPageLimit));}catch(e){creationPage={Success:false,Error:e.message,Total:0,Items:[]};}
 if(!creationPage.Success){document.getElementById('creationRowsWindow').innerHTML='<div class=""creation-empty-inspector"">'+esc(creationPage.Error||'Could not load creation results.')+'</div>';return;}
 creationPageOffset=creationPage.Offset||0;renderCreationRows();
}
function creationListScrolled(){scheduleMachineryScrollbars();if(creationFetchTimer)window.clearTimeout(creationFetchTimer);creationFetchTimer=window.setTimeout(function(){loadCreationPage(false);},55);}
function renderCreationRows(){
 var page=creationPage||{Total:0,Offset:0,Items:[]},space=document.getElementById('creationVirtualSpace'),windowRows=document.getElementById('creationRowsWindow'),rangeStart=page.Total?Number(page.Offset)+1:0,rangeEnd=Math.min(Number(page.Total)||0,Number(page.Offset)+(page.Items?page.Items.length:0));space.style.height=Math.max(1,page.Total*creationRowHeight)+'px';windowRows.style.top=(page.Offset*creationRowHeight)+'px';document.getElementById('creationListCount').innerText='RESULTS '+formatCreationNumber(rangeStart)+'–'+formatCreationNumber(rangeEnd)+' OF '+formatCreationNumber(page.Total);var html='',items=page.Items||[];
 for(var i=0;i<items.length;i++){var item=items[i],key=encodeURIComponent(item.Key||''),checked=!!creationSelected[item.Key],protectedRow=!item.CanDelete,uncertain=!!item.IndividualOnly,icon=item.RepresentativeIconDataUrl?'<img src=""'+esc(item.RepresentativeIconDataUrl)+'"" alt=""""/>':'<span>'+esc(String(item.Name||'?').charAt(0))+'</span>';
  var metrics=item.EntityKind==='HARVESTABLE'?'<span><b>1</b> WORLD OBJECT</span><span>'+esc(item.ObjectFamily||'ENVIRONMENT')+'</span><span>READ-ONLY AUDIT</span>':'<span><b>'+esc(formatCreationNumber(item.BlockCount))+'</b> BLOCKS</span><span><b>'+esc(formatCreationNumber(Number(item.PartCount)+Number(item.WedgeCount)))+'</b> PARTS</span><span><b>'+esc(item.BodyCount)+'</b> BODIES</span><span><b>'+esc(item.JointCount)+'</b> JOINTS</span><span>'+esc(item.Anchored?'ANCHORED':'DYNAMIC')+'</span>'+(item.NonEmptyContainers?'<span class=""creation-row-storage"">STORAGE: '+esc(item.StoredItemQuantity)+'</span>':'');var selector=protectedRow||uncertain?'<span class=""creation-row-lock"">'+(protectedRow?'&#128274;':'!')+'</span>':'<button type=""button"" role=""checkbox"" aria-checked=""'+(checked?'true':'false')+'"" aria-label=""'+(checked?'Remove from cleanup selection':'Add to cleanup selection')+'"" title=""'+(checked?'REMOVE FROM CLEANUP SET':'ADD TO CLEANUP SET')+'"" class=""creation-row-check'+(checked?' locked':'')+'"" onclick=""return toggleCreationSelection(event,\''+key+'\')""></button>';html+='<div class=""creation-row'+(protectedRow?' protected':'')+(uncertain?' uncertain':'')+(creationDetailKey===item.Key?' selected':'')+'"" onclick=""inspectCreation(\''+key+'\')"">'+selector+'<div class=""creation-row-icon"">'+icon+'</div><div class=""creation-row-main""><div class=""creation-row-name""><b>'+esc(item.Name)+'</b><span>'+esc(item.Classification)+' · '+esc(item.Confidence)+'</span></div><div class=""creation-row-world"">'+esc(item.WorldName)+'<br/>'+esc(shortPosition(item.Position))+'</div></div><div class=""creation-row-metrics"">'+metrics+'</div></div>';
 }
 windowRows.innerHTML=html||'<div class=""creation-empty-inspector"">NO CREATIONS MATCH THESE FILTERS.</div>';scheduleMachineryScrollbars();
}
function toggleCreationSelection(e,key){e=e||window.event;if(e.stopPropagation)e.stopPropagation();e.cancelBubble=true;var decoded=decodeURIComponent(key),control=e.currentTarget||e.srcElement,selected;if(creationSelected[decoded]){delete creationSelected[decoded];creationSelectedCount--;selected=false;}else{creationSelected[decoded]=true;creationSelectedCount++;selected=true;}if(control){control.className='creation-row-check'+(selected?' locked':'');control.setAttribute('aria-checked',selected?'true':'false');control.setAttribute('aria-label',selected?'Remove from cleanup selection':'Add to cleanup selection');control.title=selected?'REMOVE FROM CLEANUP SET':'ADD TO CLEANUP SET';}updateCreationSelectionTray();return false;}
function clearCreationSelection(){creationSelected={};creationSelectedCount=0;updateCreationSelectionTray();renderCreationRows();}
function updateCreationSelectionTray(){document.getElementById('creationSelectionCount').innerText=creationSelectedCount+' CREATION'+(creationSelectedCount===1?'':'S')+' SELECTED';document.getElementById('creationClearSelection').disabled=creationSelectedCount===0;document.getElementById('creationReviewSelected').disabled=creationSelectedCount===0;}
function inspectCreation(encoded){
 var key=decodeURIComponent(encoded);creationDetailKey=key;try{creationDetail=parseResult(window.external.GetCreationDetail(creationOperationId,key));}catch(e){creationDetail=null;}creationInspectorTab='overview';renderCreationInspector();renderCreationRows();
}
function setCreationInspectorTab(tab){creationInspectorTab=tab;renderCreationInspector();}
function renderCreationInspector(){
 var detail=creationDetail,body=document.getElementById('creationInspectorScroll');var tabs=['overview','items','safety'];for(var i=0;i<tabs.length;i++)document.getElementById('creationTab'+tabs[i].charAt(0).toUpperCase()+tabs[i].slice(1)).className='creation-tab'+(creationInspectorTab===tabs[i]?' active':'');
 if(!detail||!detail.Key){document.getElementById('creationInspectorName').innerText='SELECT AN OBJECT';body.innerHTML='<div class=""creation-empty-inspector"">SELECT A ROW TO INSPECT THIS WORLD OBJECT.</div>';return;}
 document.getElementById('creationInspectorName').innerText=detail.Name||'PHYSICAL CREATION';document.getElementById('creationInspectorState').innerText=(detail.Classification||'')+' · '+(detail.Confidence||'');var html='';
 if(creationInspectorTab==='overview'){html='<div class=""creation-detail-grid"">'+creationDetailStat('WORLD',detail.WorldName)+creationDetailStat('POSITION',shortPosition(detail.Position))+creationDetailStat('ENTITY',detail.EntityKind||'PHYSICAL CREATION')+creationDetailStat('FAMILY',detail.ObjectFamily||'CREATIONS')+creationDetailStat('BLOCKS',formatCreationNumber(detail.BlockCount))+creationDetailStat('PARTS',formatCreationNumber(Number(detail.PartCount)+Number(detail.WedgeCount)))+creationDetailStat('BODIES',detail.BodyCount)+creationDetailStat('JOINTS',detail.JointCount)+'</div>';
 }else if(creationInspectorTab==='items'){var items=detail.Items||[];for(var j=0;j<items.length;j++){var item=items[j],icon=item.IconDataUrl?'<img src=""'+esc(item.IconDataUrl)+'"" alt=""""/>':'';html+='<div class=""creation-item-line"" title=""Show only creations containing this item"" onclick=""filterCreationItem(\''+encodeURIComponent(item.Uuid||'')+'\')"">'+icon+'<div><b>'+esc(item.Name)+'</b><small>'+esc(item.Kind)+' · '+esc(item.Uuid)+'</small></div><span>&times;'+esc(formatCreationNumber(item.Quantity))+'</span></div>';}if(!html)html='<div class=""creation-empty-inspector"">NO BUILD ITEMS WERE DECODED.</div>';
 }else{var evidence=detail.SafetyEvidence||[];html+='<div class=""creation-safety-line '+(detail.CanDelete?'':'bad')+'"">'+esc(detail.CanDelete?(detail.IndividualOnly?'INDIVIDUAL REVIEW REQUIRED':'ELIGIBLE FOR REVIEWED CLEANUP'):(detail.ProtectionReason||'THIS STRUCTURE IS VIEW-ONLY'))+'</div>';if(detail.NonEmptyContainers)html+='<div class=""creation-safety-line bad"">'+esc(detail.NonEmptyContainers)+' non-empty container(s), '+esc(detail.OccupiedStorageSlots)+' occupied slot(s), and '+esc(detail.StoredItemQuantity)+' stored item(s) will be lost.</div>';for(var k=0;k<evidence.length;k++)html+='<div class=""creation-safety-line"">'+esc(evidence[k])+'</div>';if(detail.CanDelete)html+='<button type=""button"" class=""btn btn-danger"" style=""width:100%;margin-top:9px"" onclick=""reviewCreationKey()"">REVIEW THIS CREATION</button>';
 }
 body.innerHTML=html;body.scrollTop=0;scheduleMachineryScrollbars();
}
function creationDetailStat(label,value){return '<div class=""creation-detail-stat""><div><b>'+esc(label)+'</b><span>'+esc(value)+'</span></div></div>';}
function filterCreationItem(encoded){creationContainsUuid=decodeURIComponent(encoded);var input=document.getElementById('creationSearch');input.value='';input.placeholder='CONTAINS ITEM: '+creationContainsUuid;creationFiltersChanged();}
function reviewCreationKey(){if(!creationDetailKey)return;buildCreationPreview({UseFiltered:false,Keys:[creationDetailKey],Query:null});}
function reviewCreationSelection(filtered){var keys=[];if(!filtered)for(var key in creationSelected)if(creationSelected.hasOwnProperty(key)&&creationSelected[key])keys.push(key);buildCreationPreview({UseFiltered:!!filtered,Keys:keys,Query:filtered?readCreationQuery():null});}
function buildCreationPreview(request){
 if(operationBusy){showUpdateToast('CLEANUP SET WAITING','Another ScrapLab operation is still finishing. Try again in a moment.','bad',5500);return;}
 if(!ensureGameClosed()){showUpdateToast('CLOSE SCRAP MECHANIC','Creation review and cleanup are offline operations. Close the game completely, then try again.','bad',7000);return;}
 var filtered=!!request.UseFiltered,button=document.getElementById(filtered?'creationBuildFilterSet':'creationReviewSelected'),oldText=button?button.innerText:'',pageStatus=document.getElementById('creationPageStatus');
 if(button){button.disabled=true;button.innerText=filtered?'BUILDING REVIEW...':'CHECKING SELECTION...';}
 if(pageStatus)pageStatus.innerText='BUILDING SAFE CLEANUP REVIEW...';
 window.setTimeout(function(){
  var preview;try{preview=parseResult(window.external.BuildCreationCleanupPreview(creationOperationId,JSON.stringify(request)));}catch(e){preview={Success:false,Error:e.message};}
  if(button){button.disabled=false;button.innerText=oldText;}
  if(pageStatus&&creationSummary)pageStatus.innerText=formatCreationNumber(creationSummary.TotalCreations)+' WORLD OBJECTS · '+formatCreationNumber(creationSummary.WorldCount)+' WORLDS';
  if(!preview.Success){showUpdateToast('CLEANUP SET BLOCKED',preview.Error||'No safely removable creations match the current filters.','bad',7500);return;}
  creationCleanupPreview=preview;renderCreationCleanupReview();
 },35);
}
function renderCreationCleanupReview(){
 var p=creationCleanupPreview;if(!p)return;document.getElementById('creationCleanupTitle').innerText='DELETE '+p.CreationCount+' REVIEWED CREATION'+(p.CreationCount===1?'?':'S?');document.getElementById('creationCleanupStats').innerHTML=creationCleanupStat('CREATIONS',p.CreationCount)+creationCleanupStat('BODIES',p.BodyCount)+creationCleanupStat('JOINTS',p.JointCount)+creationCleanupStat('BLOCKS',formatCreationNumber(p.BlockCount))+creationCleanupStat('PARTS',formatCreationNumber(p.PartCount))+creationCleanupStat('WORLDS',p.Worlds?p.Worlds.length:0)+creationCleanupStat('STORED ITEMS',formatCreationNumber(p.StoredItemQuantity))+creationCleanupStat('EXCLUDED',p.ExcludedCount);
 var names=p.Names||[],html='';for(var i=0;i<names.length;i++)html+='<div><b>'+esc(names[i])+'</b><button type=""button"" style=""float:right;color:#ff9b7f;background:#351812;border:1px solid #9b3c27;cursor:pointer"" onclick=""removeCreationPreviewKey('+i+')"">REMOVE</button></div>';if(p.CreationCount>names.length)html+='<div>...AND '+esc(p.CreationCount-names.length)+' MORE REVIEWED CREATIONS</div>';document.getElementById('creationReviewList').innerHTML=html;document.getElementById('creationCleanupWarnings').innerHTML=(p.UnknownUuidCreations?'<div class=""banner banner-warn"">'+esc(p.UnknownUuidCreations)+' selected creation(s) contain unknown or modded UUIDs.</div>':'')+(p.NonEmptyContainers?'<div class=""banner banner-error"">'+esc(p.NonEmptyContainers)+' non-empty storage container(s) will be deleted.</div>':'');
 document.getElementById('creationStorageAck').checked=false;document.getElementById('creationUncertainAck').checked=false;document.getElementById('creationStorageAckWrap').style.display=p.RequiresStorageAcknowledgement?'block':'none';document.getElementById('creationUncertainAckWrap').style.display=p.RequiresUncertainAcknowledgement?'block':'none';document.getElementById('creationCleanupConfirm').innerHTML='<span>!</span>DELETE '+p.CreationCount+' SELECTED CREATION'+(p.CreationCount===1?'':'S');updateCreationCleanupConfirm();document.getElementById('creationCleanupModal').className='hotfix-modal creation-cleanup-modal show';scheduleMachineryScrollbars();
}
function creationCleanupStat(label,value){return '<div class=""creation-cleanup-stat""><div><b>'+esc(label)+'</b><span>'+esc(value)+'</span></div></div>';}
function removeCreationPreviewKey(index){var p=creationCleanupPreview;if(!p||!p.CreationKeys)return;var keys=[];for(var i=0;i<p.CreationKeys.length;i++)if(i!==index)keys.push(p.CreationKeys[i]);closeCreationCleanupReview();if(keys.length)buildCreationPreview({UseFiltered:false,Keys:keys,Query:null});}
function updateCreationCleanupConfirm(){var p=creationCleanupPreview,enabled=!!p&&(!p.RequiresStorageAcknowledgement||document.getElementById('creationStorageAck').checked)&&(!p.RequiresUncertainAcknowledgement||document.getElementById('creationUncertainAck').checked);document.getElementById('creationCleanupConfirm').disabled=!enabled;}
function closeCreationCleanupReview(){var modal=document.getElementById('creationCleanupModal');if(modal)modal.className='hotfix-modal creation-cleanup-modal';creationCleanupPreview=null;scheduleMachineryScrollbars();}
function beginCreationCleanup(){
 if(!creationCleanupPreview||!ensureGameClosed())return;var ack={StorageLoss:!!document.getElementById('creationStorageAck').checked,UncertainRisk:!!document.getElementById('creationUncertainAck').checked};var start;try{start=parseResult(window.external.BeginCreationCleanup(creationCleanupPreview.Token,JSON.stringify(ack)));}catch(e){start={Success:false,Error:e.message};}if(!start.Success){showUpdateToast('CLEANUP BLOCKED',start.Error||'Cleanup could not start.','bad',7000);return;}creationCleanupOperationId=start.OperationId||'';closeCreationCleanupReview();busy(true,'VERIFYING CREATION CLEANUP','Creating a checksum-verified backup and resolving every selected dependency.');pollCreationCleanup();
}
function pollCreationCleanup(){
 var status;try{status=parseResult(window.external.GetCreationCleanupStatus(creationCleanupOperationId));}catch(e){status={Success:false,Terminal:true,Error:e.message};}if(!status.Success){creationCleanupOperationId='';busy(false);showUpdateToast('CLEANUP FAILED',status.Error||'The cleanup operation was lost.','bad',8000);return;}var progress=status.Progress||{};setBusyProgress(Number(progress.OverallPercent)||0,progress.StageLabel||'VERIFYING');document.getElementById('busyText').innerText=progress.Message||'Verifying the selected creation records.';
 if(!status.Terminal){creationCleanupPollTimer=window.setTimeout(pollCreationCleanup,180);return;}var result=status.Result||{};creationCleanupOperationId='';busy(false);if(!result.Success){showUpdateToast('CLEANUP FAILED',(result.Error||status.Error||'The save was not changed.')+(result.BackupPath?' Backup: '+result.BackupPath:''),'bad',10000);return;}lastBackupPath=result.BackupPath||'';showUpdateToast('CREATION CLEANUP VERIFIED',result.CreationsRemoved+' creation(s) removed. Backup: '+result.BackupPath,'good',10000);closeCreationCleaner();creationOperationId='';creationSummary=null;creationStatus=null;creationPath='';creationSelected={};creationSelectedCount=0;creationDetail=null;creationDetailKey='';creationReopenAfterScan=true;window.setTimeout(beginCreationScan,420);
}
function droppedItemsSection(data){
 if(!data.DroppedItemsScanned){
  return '<div class=""drop-zone"" id=""droppedItemsZone""><div class=""drop-scan-panel"">'+
   '<b>LOOSE ITEMS HAVE NOT BEEN SCANNED</b><p>Scan this world to view dropped-item cards, totals, despawn timers, and safe cleanup options.</p>'+
   '<button type=""button"" class=""btn btn-primary"" id=""scanDroppedItemsBtn"" onclick=""scanDroppedItems()"" '+(operationBusy||gameRunning?'disabled=""disabled""':'')+'>SCAN LOOSE ITEMS</button></div></div>';
 }
 var items=data.DroppedItems||[],count=Number(data.DroppedItemCount)||items.length,quantity=Number(data.DroppedItemQuantity)||0;
 var html='<div class=""drop-zone"" id=""droppedItemsZone""><div class=""drop-zone-head""><div class=""drop-zone-title"">'+
 '<b>VALUE-SORTED RECOVERY</b><strong>DROPPED ITEMS IN THIS WORLD</strong></div><div class=""drop-zone-summary"">'+
 '<span class=""drop-count""><b>'+esc(count)+'</b> STACK'+(count===1?'':'S')+'</span>'+
  '<span class=""drop-count""><b>'+esc(quantity)+'</b> ITEM'+(quantity===1?'':'S')+'</span>'+
  '<button type=""button"" class=""drop-collapse'+(droppedItemsCollapsed?' is-collapsed':'')+'"" id=""dropCollapseBtn"" '+
  'onclick=""toggleDroppedItems()"" title=""'+(droppedItemsCollapsed?'Expand item list':'Collapse item list')+'"" '+
  'aria-label=""'+(droppedItemsCollapsed?'Expand item list':'Collapse item list')+'"" aria-expanded=""'+(!droppedItemsCollapsed)+'"">'+
  '<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path d=""M5 15 L12 8 L19 15""></path></svg></button>'+
  '<button type=""button"" class=""btn btn-summary"" id=""itemSummaryBtn"" onclick=""openItemSummary()"" '+(items.length?'':'disabled=""disabled""')+'>ITEM TOTALS</button>'+
  '<button type=""button"" class=""btn btn-expired"" id=""clearExpiredItemsBtn"" onclick=""requestExpiredDroppedItemClear()"" '+
  (data.CanClearExpiredDroppedItems&&!operationBusy?'':'disabled=""disabled""')+'>CLEAR EXPIRED ('+esc(data.ExpiredDroppedItemCount||0)+')</button>'+
  '<button type=""button"" class=""btn btn-danger"" id=""clearDroppedItemsBtn"" onclick=""requestDroppedItemClear(0)"" '+
  (data.CanClearDroppedItems&&!operationBusy?'':'disabled=""disabled""')+'>CLEAR ALL DROPPED ITEMS</button></div></div>'+
  '<div class=""drop-items-body"" id=""droppedItemsBody""'+(droppedItemsCollapsed?' hidden=""hidden""':'')+'>';
 if(items.length){
  html+='<div class=""drop-grid"">';
  for(var i=0;i<items.length;i++)html+=droppedItemCard(items[i],!!data.CanClearDroppedItems&&!operationBusy,data.DroppedItemIcons||{});
  html+='</div>';
 }else{
  html+='<div class=""drop-empty"">NO LOOSE INVENTORY PICKUPS ARE STORED IN THIS WORLD.</div>';
 }
 if(Number(data.UnreadableDroppedItemCount)>0)html+='<div class=""drop-warning""><b>SAFE SKIP:</b> '+
  esc(data.UnreadableDroppedItemCount)+' loose record(s) could not be proven safe and were excluded from removal.</div>';
 return html+'</div></div>';
}
function toggleDroppedItems(){
 droppedItemsCollapsed=!droppedItemsCollapsed;
 var body=document.getElementById('droppedItemsBody'),button=document.getElementById('dropCollapseBtn');
 if(body)body.hidden=droppedItemsCollapsed;
 if(button){
  button.className='drop-collapse'+(droppedItemsCollapsed?' is-collapsed':'');
  button.title=droppedItemsCollapsed?'Expand item list':'Collapse item list';
  button.setAttribute('aria-label',button.title);
  button.setAttribute('aria-expanded',String(!droppedItemsCollapsed));
 }
 updateScrollBar();
}
function droppedItemCard(item,canRemove,icons){
 var iconUrl=droppedIconUrl(item,icons),icon=iconUrl?
  '<img class=""drop-icon"" src=""'+esc(iconUrl)+'"" alt="""" />':
  '<span class=""drop-icon-fallback"">'+esc(String(item.Name||'?').charAt(0).toUpperCase()||'?')+'</span>';
 var remaining=droppedLifetime(item),lifeClass=item.Expired?' expired':(Number(item.RemainingSeconds)>0&&Number(item.RemainingSeconds)<=300?' soon':'');
 var description=item.Description||'Loose Scrap Mechanic inventory pickup.';
 var details='<span class=""drop-detail drop-value""><b>'+esc(item.ValueTier||'STANDARD')+'</b></span>'+
  '<span class=""drop-detail"">WORLD <b>'+esc(item.WorldName||('World '+item.WorldId))+'</b></span>'+
  '<span class=""drop-detail"">XYZ <b>'+esc(shortPosition(item.Position))+'</b></span>';
 if(item.Epic)details+='<span class=""drop-detail""><b>EPIC</b></span>';
 if(item.QuestItem)details+='<span class=""drop-detail""><b>QUEST ITEM</b></span>';
 return '<div class=""drop-wrap""><div class=""drop-card""><div class=""drop-icon-frame"">'+icon+
  '<span class=""drop-quantity"">&times;'+esc(item.Quantity)+'</span></div>'+
  '<button type=""button"" class=""drop-remove"" onclick=""requestDroppedItemClear('+esc(item.EntityId)+')"" '+
  (canRemove?'':'disabled=""disabled""')+'>REMOVE ITEM</button><div class=""drop-copy"">'+
  '<span class=""drop-kind"">'+esc(item.DropType||'Loose pickup')+'</span><span class=""drop-name"">'+esc(item.Name||'Unknown item')+'</span>'+
  '<p class=""drop-description"">'+esc(description)+'</p><span class=""drop-life'+lifeClass+'"">'+esc(remaining)+'</span>'+
  '<div class=""drop-detail-row"">'+details+'</div></div></div></div>';
}
function droppedIconUrl(item,icons){
 if(!item||!icons)return '';
 return icons[item.Uuid]||icons[String(item.Uuid||'').toLowerCase()]||'';
}
function shortPosition(position){
 if(!position)return 'NOT STORED';
 return Number(position.X).toFixed(1)+', '+Number(position.Y).toFixed(1)+', '+Number(position.Z).toFixed(1);
}
function droppedLifetime(item){
 if(item.Expired)return 'EXPIRED - PENDING WORLD CLEANUP';
 var seconds=Number(item.RemainingSeconds)||0;
 if(!item.KillTick)return 'NO EXPIRY TICK STORED';
 if(seconds<=0)return 'EXPIRES WHEN WORLD RESUMES';
 var hours=Math.floor(seconds/3600),minutes=Math.floor((seconds%3600)/60),secs=Math.floor(seconds%60),parts=[];
 if(hours)parts.push(hours+'H');
 if(minutes||hours)parts.push(minutes+'M');
 parts.push(secs+'S');
 return 'DESPAWNS IN '+parts.join(' ');
}
function openItemSummary(){
 if(operationBusy||!lastAnalysis||!lastAnalysis.DroppedItemsScanned)return;
 var items=lastAnalysis.DroppedItems||[],groups={},totalQuantity=0,expiredStacks=0;
 for(var i=0;i<items.length;i++){
  var item=items[i],key=String(item.Uuid||item.Name||('item-'+i)).toLowerCase(),group=groups[key];
  if(!group){
   group=groups[key]={Uuid:item.Uuid,Name:item.Name||'Unknown item',Quantity:0,Stacks:0,
    ValueScore:Number(item.ValueScore)||0,ValueTier:item.ValueTier||'STANDARD'};
  }
  group.Quantity+=Number(item.Quantity)||0;group.Stacks++;
  group.ValueScore=Math.max(group.ValueScore,Number(item.ValueScore)||0);
  if(item.Expired)expiredStacks++;
  totalQuantity+=Number(item.Quantity)||0;
 }
 var totals=[];
 for(var key in groups)if(groups.hasOwnProperty(key))totals.push(groups[key]);
 totals.sort(function(a,b){
  return b.ValueScore-a.ValueScore||b.Quantity-a.Quantity||
   String(a.Name).localeCompare(String(b.Name));
 });
 document.getElementById('itemSummaryStats').innerHTML=
  itemSummaryStat('UNIQUE ITEMS',totals.length)+itemSummaryStat('TOTAL QUANTITY',totalQuantity)+
  itemSummaryStat('LOOSE STACKS',items.length)+itemSummaryStat('EXPIRED STACKS',expiredStacks);
 var html='';
 for(var j=0;j<totals.length;j++){
  var total=totals[j],iconUrl=droppedIconUrl(total,lastAnalysis.DroppedItemIcons||{}),icon=iconUrl?
   '<img src=""'+esc(iconUrl)+'"" alt="""" />':
   '<span>'+esc(String(total.Name||'?').charAt(0).toUpperCase()||'?')+'</span>';
  html+='<div class=""item-summary-row""><div class=""item-summary-icon"">'+icon+'</div>'+
   '<div class=""item-summary-copy""><b>'+esc(total.Name)+'</b><span>'+esc(total.ValueTier)+
   ' - '+esc(total.Stacks)+' STACK'+(total.Stacks===1?'':'S')+'</span></div>'+
   '<div class=""item-summary-amount""><strong>&times;'+esc(total.Quantity)+'</strong><span>TOTAL ITEMS</span></div></div>';
 }
 var summaryList=document.getElementById('itemSummaryList');
 summaryList.innerHTML=html||'<div class=""item-summary-empty"">NO LOOSE ITEMS WERE FOUND IN THIS WORLD.</div>';
 summaryList.scrollTop=0;
 summaryList.onscroll=updateItemSummaryScroll;
 summaryList.onmousewheel=function(e){return smoothWheelInput(summaryList,e,true);};
 document.getElementById('itemSummaryModal').className='hotfix-modal item-summary-modal show';
 window.setTimeout(updateItemSummaryScroll,30);
}
function itemSummaryStat(label,value){
 return '<div class=""item-summary-stat""><b>'+esc(label)+'</b><strong>'+esc(value)+'</strong></div>';
}
function updateItemSummaryScroll(){
 var pane=document.getElementById('itemSummaryList'),track=document.getElementById('itemSummaryScrollTrack'),thumb=document.getElementById('itemSummaryScrollThumb');
 if(!pane||!track||!thumb)return;
 var viewport=pane.clientHeight,total=pane.scrollHeight,usable=Math.max(1,track.clientHeight-30);
 if(total<=viewport+1){
  thumb.className='item-summary-scroll-thumb disabled';thumb.style.height=Math.max(38,usable)+'px';thumb.style.top='15px';return;
 }
 thumb.className='item-summary-scroll-thumb';
 var height=Math.max(38,Math.floor(usable*viewport/total)),travel=Math.max(0,usable-height),maximum=total-viewport;
 thumb.style.height=height+'px';
 thumb.style.top=(15+(maximum>0?Math.round(travel*pane.scrollTop/maximum):0))+'px';
}
function itemSummaryThumbDown(e){
 e=e||window.event;var thumb=document.getElementById('itemSummaryScrollThumb');
 if(String(thumb.className).indexOf('disabled')>=0)return false;
 stopSmoothScroll(document.getElementById('itemSummaryList'));
 itemSummaryScrollDrag=true;itemSummaryScrollDragY=e.clientY;itemSummaryScrollDragTop=parseInt(thumb.style.top,10)||15;
 thumb.className='item-summary-scroll-thumb dragging';
 if(e.stopPropagation)e.stopPropagation();e.cancelBubble=true;if(e.preventDefault)e.preventDefault();return false;
}
function itemSummaryTrackDown(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('itemSummaryScrollThumb'))return false;
 var pane=document.getElementById('itemSummaryList'),track=document.getElementById('itemSummaryScrollTrack'),thumb=document.getElementById('itemSummaryScrollThumb');
 stopSmoothScroll(pane);
 var rect=track.getBoundingClientRect(),usable=Math.max(1,track.clientHeight-30),maximum=Math.max(0,pane.scrollHeight-pane.clientHeight);
 var ratio=Math.max(0,Math.min(1,(e.clientY-rect.top-15)/usable));
 pane.scrollTop=ratio*maximum;updateItemSummaryScroll();
 if(e.preventDefault)e.preventDefault();return false;
}
function closeItemSummary(){
 stopSmoothScroll(document.getElementById('itemSummaryList'));
 itemSummaryScrollDrag=false;
 document.getElementById('itemSummaryModal').className='hotfix-modal item-summary-modal';
}
function itemSummaryBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('itemSummaryModal'))closeItemSummary();
}
function raidMeter(tier){
 var value=Number(tier)||0,superRaid=value>5,html='<div class=""raid-meter"">';
 for(var i=1;i<=5;i++){
  var on=superRaid||i<=value;
  html+='<span class=""meter-seg '+(on?'on ':'')+(superRaid?'super':'s'+i)+'""></span>';
 }
 return html+'</div>';
}
function raidCard(r){
 var html='<div class=""raid""><div class=""raid-head""><div class=""tier-badge""><svg viewBox=""0 0 64 64"" width=""58"" height=""58"" aria-label=""Raid tier '+esc(r.Tier)+'"">'+
  '<polygon class=""tier-shape"" points=""32,3 61,32 32,61 3,32""></polygon><text class=""tier-number"" x=""32"" y=""39"">'+esc(r.Tier)+'</text></svg></div>'+
  '<div class=""raid-name""><h4>RAID '+esc(r.Number)+' &middot; TIER '+esc(r.Tier)+'</h4><p>'+esc(r.Key)+'</p></div>'+
  '<div class=""raid-meter-wrap""><div class=""meter-label""><span>RAID THREAT</span><span>'+esc(r.ThreatValue)+' / '+esc(r.MaximumThreatValue)+'</span></div>'+raidMeter(r.Tier)+'</div>'+
  '<div class=""state"">'+esc(r.State).toUpperCase()+'</div></div><div class=""raid-body"">';
 html+='<div class=""mini-grid"">'+
  mini('PLANNED ROBOTS',r.PlannedEnemyCount)+mini('SPAWN GROUPS',r.SpawnGroups)+
  mini('THREAT VALUE',r.ThreatValue+' / '+r.MaximumThreatValue)+mini('WORLD',r.WorldName||('World '+r.WorldSlot))+mini('CENTER',pos(r.Center))+
  mini('STORED CROPS',r.TrackedCrops)+mini('STALE CROPS',r.StaleCropReferences)+
  mini('LIVE RAIDERS',r.LiveRaiderReferences)+mini('TICK COUNTER',r.TickCounter)+mini('TIMEOUT TICK',r.TimeoutTick)+'</div>';
 html+='<div class=""section-label"">ROBOT WAVE COMPOSITION</div><div class=""chips"">'+chips(r.Enemies,false,'NO DECODED ENEMY GROUPS')+'</div>';
 html+='<div class=""section-label"">CROPS REGISTERED TO THIS RAID</div><div class=""chips"">'+chips(r.Crops,true,'NO CROP HISTORY STORED')+'</div>';
 html+='<div class=""section-label"">STORED TIMING VALUES</div><div class=""chips"">'+
  rawChip('savedTick',r.SavedTick)+rawChip('lastSpawnTick',r.LastSpawnTick)+rawChip('needsSpawnPoints',r.NeedsSpawnPoints?'true':'false')+
  rawChip('planting records',r.PlantingRecords)+'</div>';
 if(r.LooksStuck)html+='<div class=""note""><b>LIKELY PERMANENT RAID:</b> every saved crop reference points to a missing harvestable while the raid record remains active.</div>';
 if(r.Notes){for(var n=0;n<r.Notes.length;n++)html+='<div class=""note"">'+esc(r.Notes[n])+'</div>';}
 return html+'</div></div>';
}
function mini(label,value){return '<div class=""mini""><div><span>'+esc(label)+'</span><strong>'+esc(value)+'</strong></div></div>';}
function rawChip(label,value){return '<span class=""chip raw"">'+esc(label)+' <b>'+esc(value)+'</b></span>';}
function chips(items,isCrop,empty){
 if(!items||!items.length)return '<span class=""chip"">'+esc(empty)+'</span>';
 var html='';
 for(var i=0;i<items.length;i++)html+='<span class=""chip '+(isCrop?'crop':'')+'"">'+
  esc(items[i].Name).toUpperCase()+' <b>&times;'+esc(items[i].Quantity)+'</b></span>';
 return html;
}
function requestExpiredDroppedItemClear(){
 requestDroppedItemClear(0,true);
}
function requestDroppedItemClear(entityId,expiredOnly){
 expiredOnly=!!expiredOnly;
 if(operationBusy||!lastAnalysis||
  (expiredOnly?!lastAnalysis.CanClearExpiredDroppedItems:!lastAnalysis.CanClearDroppedItems)||
  !ensureGameClosed())return;
 pendingDroppedEntityId=Number(entityId)||0;
 pendingDroppedItem=null;
 pendingDroppedMode=expiredOnly?'expired':(pendingDroppedEntityId?'one':'all');
 var allItems=lastAnalysis.DroppedItems||[],items=[];
 for(var i=0;i<allItems.length;i++)if(!expiredOnly||allItems[i].Expired)items.push(allItems[i]);
 if(pendingDroppedEntityId){
  for(var j=0;j<allItems.length;j++)if(Number(allItems[j].EntityId)===pendingDroppedEntityId){pendingDroppedItem=allItems[j];break;}
  if(!pendingDroppedItem){showError('That loose item is no longer in the current analysis. Analyze the world again.');return;}
 }
 var mode=pendingDroppedMode,title=mode==='expired'?'CLEAR EXPIRED LOOSE ITEMS?':
  (mode==='all'?'CLEAR EVERY LOOSE WORLD ITEM?':'REMOVE THIS LOOSE WORLD ITEM?');
 var kicker='';
 kicker=mode==='expired'?'EXPIRED PICKUPS - '+items.length+' STACKS':
  (mode==='all'?'ALL DECODED PICKUPS - '+items.length+' STACKS':'ENTITY #'+pendingDroppedEntityId+' - BACKUP-FIRST REMOVAL');
 document.getElementById('itemClearTitle').innerText=title;
 document.getElementById('itemClearKicker').innerText=kicker;
 document.getElementById('itemClearIntro').innerText=mode==='expired'?
  'ScrapLab will remove only loose pickups marked Expired - Pending World Cleanup.':
  (mode==='all'?'ScrapLab will remove every safely decoded loose pickup shown in this report.':
  'ScrapLab will remove only this loose pickup and its matching Lua storage record.');
 document.getElementById('itemClearConfirmButton').innerHTML='<span>!</span>'+
  (mode==='expired'?'CLEAR EXPIRED ITEMS':(mode==='all'?'CLEAR ALL DROPPED ITEMS':'REMOVE THIS DROP'));
 document.getElementById('itemClearPreview').innerHTML=itemClearPreview(mode,items);
 document.getElementById('itemClearModal').className='hotfix-modal item-clear-modal show';
 window.setTimeout(function(){document.getElementById('itemClearConfirmButton').focus();},30);
}
function itemClearPreview(mode,items){
 if(mode!=='one'){
  var quantity=0;
  for(var i=0;i<items.length;i++)quantity+=Number(items[i].Quantity)||0;
  return '<div class=""item-confirm-icon""><span class=""item-confirm-fallback"">'+esc(items.length)+'</span></div>'+
   '<div class=""item-confirm-copy""><b>'+(mode==='expired'?'EXPIRED PICKUPS ONLY':'ALL LOOSE PICKUPS')+'</b><span>'+
   esc(quantity)+' total item(s) across '+esc(items.length)+
   ' stack(s). Placed creations and player inventories are not included.</span></div>';
 }
 var item=pendingDroppedItem||{},iconUrl=droppedIconUrl(item,lastAnalysis.DroppedItemIcons||{}),icon=iconUrl?
  '<img src=""'+esc(iconUrl)+'"" alt="""" />':
  '<span class=""item-confirm-fallback"">'+esc(String(item.Name||'?').charAt(0).toUpperCase())+'</span>';
 return '<div class=""item-confirm-icon"">'+icon+'</div><div class=""item-confirm-copy""><b>'+
  esc(item.Name||'Unknown item')+' &times;'+esc(item.Quantity||0)+'</b><span>'+esc(item.WorldName||('World '+item.WorldId))+
  ' &middot; '+esc(shortPosition(item.Position))+' &middot; '+esc(droppedLifetime(item))+'</span></div>';
}
function itemClearBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('itemClearModal'))closeItemClearConfirm();
}
function closeItemClearConfirm(){
 document.getElementById('itemClearModal').className='hotfix-modal item-clear-modal';
 pendingDroppedItem=null;pendingDroppedEntityId=0;pendingDroppedMode='';
}
function confirmDroppedItemClear(){
 if(operationBusy)return;
 var targetId=pendingDroppedEntityId,targetItem=pendingDroppedItem,mode=pendingDroppedMode;
 var expiredOnly=mode==='expired';
 document.getElementById('itemClearModal').className='hotfix-modal item-clear-modal';
 pendingDroppedItem=null;pendingDroppedEntityId=0;pendingDroppedMode='';
 if(!ensureGameClosed())return;
 busy(true,targetId?'REMOVING ONE LOOSE PICKUP':(expiredOnly?'CLEARING EXPIRED PICKUPS':'CLEARING LOOSE WORLD ITEMS'),
  'Creating and verifying a safety backup before the database transaction.');
 window.setTimeout(function(){
  if(!ensureGameClosed()){busy(false);return;}
  var data=expiredOnly?
   parseResult(window.external.ClearExpiredDroppedItems(currentPath)):
   parseResult(window.external.ClearDroppedItems(currentPath,targetId));
  busy(false);
  if(data.Cancelled)return;
  if(!data.Success){
   renderAnalysis(lastAnalysis);
   document.getElementById('result').insertAdjacentHTML('afterbegin','<div class=""banner banner-error""><b>ITEM REMOVAL STOPPED.</b> '+
    esc(data.Error||'The loose-item repair did not complete.')+'</div>');
   updateScrollBar();return;
  }
  lastBackupPath=data.BackupPath||'';
  clearPerformanceState(false);
  lastAnalysis=data.After;
  renderAnalysis(lastAnalysis);
  var removedName=targetItem?(targetItem.Name||'Loose pickup'):'Loose world items';
  var message=targetId?
   esc(removedName)+' was removed after full database verification.':
   esc(data.ItemsRemoved)+(expiredOnly?' expired':'')+' stack(s), containing '+esc(data.QuantityRemoved)+
   ' total item(s), were removed and verified.';
  var html='<div class=""banner banner-good""><b>LOOSE ITEM CLEANUP COMPLETE.</b> '+message+'</div>';
  if(lastBackupPath)html+='<div class=""success-box"" style=""margin-bottom:10px""><div class=""backup-label"">VERIFIED SAFETY BACKUP</div>'+
   '<div class=""path"">'+esc(lastBackupPath)+'</div><div style=""margin-top:12px""><button class=""btn"" onclick=""openBackup()"">SHOW BACKUP IN FOLDER</button></div></div>';
  document.getElementById('result').insertAdjacentHTML('afterbegin',html);
  updateScrollBar();
 },busyLeadDelay());
}
function clearRaids(){
 if(!lastAnalysis||!lastAnalysis.CanClear)return;
 busy(true,'RELEASING CROPS & CLEARING RAIDS','Creating a verified backup, releasing registered crop growth, and removing stored raid state.');
 window.setTimeout(function(){
  var data=parseResult(window.external.ClearRaids(currentPath));busy(false);
  if(data.Cancelled)return;
  if(!data.Success){showError(data.Error||'The repair did not complete.');return;}
  lastBackupPath=data.BackupPath||'';
  clearPerformanceState(false);
  lastAnalysis=data.After;
  renderAnalysis(lastAnalysis);
  var cropMessage=Number(data.CropsReleased||0)+' crop'+(Number(data.CropsReleased||0)===1?' was':'s were')+' released';
  if(Number(data.CropsAlreadySafe||0)>0)cropMessage+='; '+Number(data.CropsAlreadySafe)+' already safe';
  if(Number(data.MissingCropReferences||0)>0)cropMessage+='; '+Number(data.MissingCropReferences)+' stale reference'+(Number(data.MissingCropReferences)===1?'':'s')+' skipped';
  document.getElementById('result').insertAdjacentHTML('afterbegin',
   '<div class=""banner banner-good""><b>RAIDS RESOLVED SAFELY.</b> '+esc(cropMessage)+'. The repaired save passed its final integrity check.</div>'+
   '<div class=""success-box"" style=""margin-bottom:10px""><div class=""backup-label"">VERIFIED SAFETY BACKUP</div><div class=""path"">'+esc(lastBackupPath)+'</div>'+
   '<div style=""margin-top:12px""><button class=""btn"" onclick=""openBackup()"">SHOW BACKUP IN FOLDER</button></div></div>');
  updateScrollBar();
 },busyLeadDelay());
}
function repairOrphanedCrops(){
 if(!lastAnalysis||!lastAnalysis.CanRepairOrphanedCrops)return;
 var expected=Number(lastAnalysis.OrphanedRaidCropCount||0);
 busy(true,'RELEASING ORPHANED CROPS','Creating a verified backup and repairing only crops that are no longer linked to an active raid.');
 window.setTimeout(function(){
  var data=parseResult(window.external.RepairOrphanedRaidCrops(currentPath,expected));busy(false);
  if(data.Cancelled)return;
  if(!data.Success){showError(data.Error||'The orphaned crop repair did not complete.');return;}
  lastBackupPath=data.BackupPath||'';
  clearPerformanceState(false);
  lastAnalysis=data.After;
  renderAnalysis(lastAnalysis);
  document.getElementById('result').insertAdjacentHTML('afterbegin',
   '<div class=""banner banner-good""><b>CROP GROWTH RELEASED.</b> '+esc(Number(data.CropsReleased||0))+
   ' orphaned crop'+(Number(data.CropsReleased||0)===1?' is':'s are')+' no longer waiting for a deleted raid.</div>'+
   '<div class=""success-box"" style=""margin-bottom:10px""><div class=""backup-label"">VERIFIED SAFETY BACKUP</div><div class=""path"">'+esc(lastBackupPath)+'</div>'+
   '<div style=""margin-top:12px""><button class=""btn"" onclick=""openBackup()"">SHOW BACKUP IN FOLDER</button></div></div>');
  updateScrollBar();
 },busyLeadDelay());
}
var lastGameBackupPath='';
function installRaidHotfix(){
 if(operationBusy)return;
 var modal=document.getElementById('hotfixModal');
 modal.className='hotfix-modal show';
 window.setTimeout(function(){document.getElementById('hotfixConfirmButton').focus();},30);
}
function hotfixBackdropClick(e){
 e=e||window.event;
 if((e.target||e.srcElement)===document.getElementById('hotfixModal'))closeHotfixConfirm();
}
function closeHotfixConfirm(){
 document.getElementById('hotfixModal').className='hotfix-modal';
}
function confirmHotfixInstall(){
 closeHotfixConfirm();
 busy(true,'VERIFYING GAME FILES','Checking original and previous ScrapLab states before a cumulative update.');
 window.setTimeout(function(){
  var data=parseResult(window.external.InstallRaidHotfix());busy(false);
  if(data.Cancelled)return;
  if(!data.Success){
   renderAnalysis(lastAnalysis);
   document.getElementById('result').insertAdjacentHTML('afterbegin','<div class=""banner banner-error"">'+esc(data.Error||'The game hotfix was not installed.')+'</div>');
   updateScrollBar();return;
  }
  lastGameBackupPath=data.BackupPath||'';
  renderAnalysis(lastAnalysis);
  var title=data.AlreadyPatched?'GAME HOTFIX ALREADY UP TO DATE.':'GAME HOTFIX UPDATED.';
   var detail=data.AlreadyPatched?'The latest verified cumulative 1.0.2 patch is already present.':'Updated '+esc(data.FilesPatched)+' verified game scripts for Scrap Mechanic '+esc(data.GameVersion)+'. Game cache reset; the next normal launch may take a little longer.';
  var html='<div class=""banner banner-good""><b>'+title+'</b> '+detail+'</div>';
  if(lastGameBackupPath)html+='<div class=""success-box"" style=""margin-bottom:10px""><div class=""backup-label"">VERIFIED GAME-SCRIPT BACKUP</div>'+
   '<div class=""path"">'+esc(lastGameBackupPath)+'</div><div style=""margin-top:12px""><button class=""btn"" onclick=""openGameBackup()"">SHOW GAME BACKUP</button></div></div>';
  document.getElementById('result').insertAdjacentHTML('afterbegin',html);
  updateScrollBar();
 },busyLeadDelay());
}
function openBackup(){if(lastBackupPath)window.external.OpenFolder(lastBackupPath);}
function openGameBackup(){if(lastGameBackupPath)window.external.OpenFolder(lastGameBackupPath);}
</script>
</body>
</html>";
    }
}
