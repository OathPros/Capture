import {Annotation,Asset,Guide,ImageCut,Region} from './model';
import {imageLayout} from './imageLayout';

export type BatchEdit={type:'crop';region:Region}|{type:'cut';cut:ImageCut}|{type:'annotation';annotation:Annotation};
export interface BatchResult {guide:Guide;applied:number;skipped:number}

const clamp=(value:number)=>Math.max(0,Math.min(1,value));
// Coordinates are kept in source pixels so fixed-size chrome (browser bars, taskbars) lines up on every screenshot.
function mapRegion(r:Region,from:Asset,to:Asset):Region|null {
 const x=clamp(r.x*from.width/to.width),y=clamp(r.y*from.height/to.height);
 const width=Math.min(1,(r.x+r.width)*from.width/to.width)-x,height=Math.min(1,(r.y+r.height)*from.height/to.height)-y;
 return width*to.width>=1&&height*to.height>=1?{x,y,width,height}:null;
}
// A crop trims the same number of pixels from each edge, so differently sized screenshots lose the same chrome.
function mapCrop(r:Region,from:Asset,to:Asset):Region|null {
 const left=r.x*from.width,top=r.y*from.height,right=(1-r.x-r.width)*from.width,bottom=(1-r.y-r.height)*from.height;
 const width=to.width-left-right,height=to.height-top-bottom;
 return width>=1&&height>=1?{x:left/to.width,y:top/to.height,width:width/to.width,height:height/to.height}:null;
}
function mapCut(c:ImageCut,from:Asset,to:Asset):ImageCut|null {
 const scale=c.axis==='horizontal'?from.height/to.height:from.width/to.width,size=c.axis==='horizontal'?to.height:to.width;
 const start=clamp(c.start*scale),end=clamp(c.end*scale);
 return (end-start)*size>=1?{axis:c.axis,start,end}:null;
}

export function applyBatchEdit(guide:Guide,stepIds:string[],source:Asset,edit:BatchEdit):BatchResult {
 const ids=new Set(stepIds);let applied=0,skipped=0;
 const steps=guide.steps.map(step=>{
  if(!ids.has(step.id))return step;
  const asset=guide.assets.find(a=>a.id===step.assetId);
  if(!asset){skipped++;return step;}
  if(edit.type==='crop'){
   const crop=mapCrop(edit.region,source,asset);
   if(!crop){skipped++;return step;}
   applied++;return {...step,crop,needsReview:true};
  }
  if(edit.type==='cut'){
   const cut=mapCut(edit.cut,source,asset),cuts=[...(step.cuts||[]),...(cut?[cut]:[])];
   const layout=cut&&cuts.length<=32?imageLayout(asset.width,asset.height,step.crop,cuts):null;
   if(!layout?.width||!layout.height){skipped++;return step;}
   applied++;return {...step,cuts,needsReview:true};
  }
  const region=mapRegion(edit.annotation,source,asset);
  if(!region||step.annotations.length>=1000){skipped++;return step;}
  applied++;return {...step,annotations:[...step.annotations,{...edit.annotation,...region,id:crypto.randomUUID()}],needsReview:true};
 });
 return {guide:{...guide,steps},applied,skipped};
}
