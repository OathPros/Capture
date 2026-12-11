import React from 'react';
import {AnnotationKind} from './model';
import {MarkupDefaults,MarkupStyle,markupTools,styleFor} from './markupDefaults';

const clamp=(v:number,min:number,max:number)=>Math.min(max,Math.max(min,v));

export function MarkupDefaultsSettings({value,onChange}:{value:MarkupDefaults;onChange(value:MarkupDefaults):void}) {
 function set(kind:AnnotationKind,change:MarkupStyle){onChange({...value,[kind]:{...value[kind],...change}});}
 function reset(kind:AnnotationKind){const next={...value};delete next[kind];onChange(next);}
 return <section className="settings-section markup-defaults" aria-labelledby="markup-defaults-heading">
  <h2 id="markup-defaults-heading">Markup defaults</h2>
  <p className="muted">New annotations start with these styles. You can also choose “Save as default” in the screenshot editor.</p>
  {markupTools.map(({kind,name,fields})=>{const s=styleFor(kind,value),has=(f:keyof MarkupStyle)=>fields.includes(f);return <fieldset key={kind} className="markup-default" data-kind={kind}>
   <legend>{name}</legend>
   {has('stroke')&&<label>Outline<input aria-label={`${name} outline colour`} type="color" value={s.stroke} onChange={e=>set(kind,{stroke:e.target.value})}/></label>}
   {has('strokeWidth')&&<label>Width<input aria-label={`${name} outline width`} type="number" min="1" max="40" value={s.strokeWidth} onChange={e=>set(kind,{strokeWidth:clamp(Number(e.target.value)||1,1,40)})}/></label>}
   {has('fill')&&<label>{kind==='redact'?'Colour':'Fill'}<input aria-label={`${name} fill colour`} type="color" value={s.fill==='transparent'?'#ffffff':s.fill} onChange={e=>set(kind,{fill:e.target.value})}/></label>}
   {has('fill')&&kind!=='redact'&&kind!=='callout'&&<label className="inline-check"><input aria-label={`${name} no fill`} type="checkbox" checked={s.fill==='transparent'} onChange={e=>set(kind,{fill:e.target.checked?'transparent':'#ffffff'})}/>No fill</label>}
   {has('textColor')&&<label>Text<input aria-label={`${name} text colour`} type="color" value={s.textColor} onChange={e=>set(kind,{textColor:e.target.value})}/></label>}
   {has('fontSize')&&<label>Font size<input aria-label={`${name} font size`} type="number" min="8" max="256" value={s.fontSize} onChange={e=>set(kind,{fontSize:clamp(Number(e.target.value)||8,8,256)})}/></label>}
   {has('shadow')&&<label className="inline-check"><input aria-label={`${name} shadow`} type="checkbox" checked={s.shadow} onChange={e=>set(kind,{shadow:e.target.checked})}/>Shadow</label>}
   {has('blurRadius')&&<label>Strength<input aria-label={`${name} strength`} type="range" min="2" max="64" value={s.blurRadius} onChange={e=>set(kind,{blurRadius:Number(e.target.value)})}/></label>}
   <button type="button" className="quiet" disabled={!value[kind]} onClick={()=>reset(kind)}>Reset</button>
  </fieldset>;})}
  <div className="step-actions"><button type="button" disabled={!Object.keys(value).length} onClick={()=>onChange({})}>Restore all markup defaults</button></div>
 </section>;
}
