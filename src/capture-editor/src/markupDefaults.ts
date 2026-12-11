import {Annotation,AnnotationKind} from './model';

export type MarkupStyle=Partial<Pick<Annotation,'stroke'|'fill'|'textColor'|'strokeWidth'|'fontSize'|'shadow'|'blurRadius'>>;
export type MarkupDefaults=Partial<Record<AnnotationKind,MarkupStyle>>;
type Field=keyof MarkupStyle;

export const builtInStyle:Required<MarkupStyle>={stroke:'#e31837',fill:'transparent',textColor:'#202833',strokeWidth:3,fontSize:28,shadow:false,blurRadius:12};
export const markupTools:{kind:AnnotationKind;name:string;fields:Field[]}[]=[
 {kind:'arrow',name:'Arrow',fields:['stroke','strokeWidth','shadow']},
 {kind:'line',name:'Line',fields:['stroke','strokeWidth','shadow']},
 {kind:'rectangle',name:'Rectangle',fields:['stroke','strokeWidth','fill','shadow']},
 {kind:'ellipse',name:'Ellipse',fields:['stroke','strokeWidth','fill','shadow']},
 {kind:'highlight',name:'Highlight',fields:['stroke','strokeWidth','fill','shadow']},
 {kind:'text',name:'Text',fields:['textColor','fontSize','fill','shadow']},
 {kind:'callout',name:'Callout',fields:['stroke','strokeWidth','fill','textColor','fontSize','shadow']},
 {kind:'blur',name:'Blur',fields:['blurRadius']},
 {kind:'redact',name:'Redact',fields:['fill']}];
const fields:Field[]=['stroke','fill','textColor','strokeWidth','fontSize','shadow','blurRadius'];
const hex=(v:unknown):v is string=>typeof v==='string'&&/^#[0-9a-f]{6}$/i.test(v);
const inRange=(v:unknown,min:number,max:number):v is number=>typeof v==='number'&&Number.isFinite(v)&&v>=min&&v<=max;

/** Starting style for a new annotation of this kind: built-in style overlaid with the account default. */
export function styleFor(kind:AnnotationKind,defaults:MarkupDefaults|undefined):Required<MarkupStyle> {
 return {...builtInStyle,...(kind==='redact'?{fill:'#202833'}:kind==='callout'?{fill:'#ffffff'}:{}),...defaults?.[kind]};
}

export function pickStyle(value:Partial<Annotation>):MarkupStyle {
 const out:MarkupStyle={};for(const f of fields)if(value[f]!==undefined)(out as Record<string,unknown>)[f]=value[f];return out;
}

/** Drops anything the host would reject, so stale or hand-edited settings can never break the editor. */
export function cleanMarkupDefaults(value:unknown):MarkupDefaults {
 const out:MarkupDefaults={};if(!value||typeof value!=='object')return out;
 for(const {kind} of markupTools){
  const raw=(value as Record<string,unknown>)[kind];if(!raw||typeof raw!=='object')continue;const s=raw as Record<string,unknown>,style:MarkupStyle={};
  if(hex(s.stroke))style.stroke=s.stroke;if(hex(s.textColor))style.textColor=s.textColor;if(s.fill==='transparent'||hex(s.fill))style.fill=s.fill as string;
  if(inRange(s.strokeWidth,1,40))style.strokeWidth=s.strokeWidth;if(inRange(s.fontSize,8,256))style.fontSize=s.fontSize;
  if(typeof s.shadow==='boolean')style.shadow=s.shadow;if(inRange(s.blurRadius,2,64))style.blurRadius=Math.round(s.blurRadius);
  if(Object.keys(style).length)out[kind]=style;
 }
 return out;
}
