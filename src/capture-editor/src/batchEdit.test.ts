import {describe,it,expect} from 'vitest';
import {applyBatchEdit} from './batchEdit';
import {Asset,Guide,Step} from './model';

const asset=(id:string,width:number,height:number):Asset=>({id,relativePath:`assets/${id}.png`,mimeType:'image/png',width,height,sha256:'0'.repeat(64)});
const step=(id:string,assetId:string|null):Step=>({id,order:1,title:id,instruction:'',notes:'',assetId,annotations:[],needsReview:false});
const big=asset('big',2000,1000),small=asset('small',1000,500);
const guide:Guide={schemaVersion:'1.3.0',id:'g',title:'',summary:'',createdAt:'',updatedAt:'',assets:[big,small],steps:[step('a','big'),step('b','big'),step('c','small'),step('text',null)]};

describe('batch screenshot edits',()=>{
 it('crops every selected screenshot by the same pixel insets and leaves others alone',()=>{
  const r=applyBatchEdit(guide,['a','c','text'],big,{type:'crop',region:{x:0,y:.1,width:1,height:.9}});
  expect(r.applied).toBe(2);expect(r.skipped).toBe(1);
  expect(r.guide.steps[0].crop).toEqual({x:0,y:.1,width:1,height:.9});
  expect(r.guide.steps[2].crop?.y).toBeCloseTo(.2);expect(r.guide.steps[2].crop?.height).toBeCloseTo(.8);
  expect(r.guide.steps[1].crop).toBeUndefined();expect(r.guide.steps[2].needsReview).toBe(true);
 });
 it('copies annotations with fresh ids at the same pixel position, clamped to smaller images',()=>{
  const annotation={id:'x',kind:'redact' as const,x:.1,y:.1,width:.2,height:.2,fill:'#000000'};
  const r=applyBatchEdit(guide,['b','c'],big,{type:'annotation',annotation});
  const [b,c]=[r.guide.steps[1].annotations[0],r.guide.steps[2].annotations[0]];
  expect(b).toMatchObject({kind:'redact',x:.1,y:.1,fill:'#000000'});expect(b.id).not.toBe('x');expect(c.id).not.toBe(b.id);
  expect(c.x).toBeCloseTo(.2);expect(c.width).toBeCloseTo(.4);
  expect(applyBatchEdit(guide,['c'],big,{type:'annotation',annotation:{...annotation,x:.8}}).skipped).toBe(1);
 });
 it('appends cuts and skips a cut that would remove the whole image',()=>{
  const r=applyBatchEdit(guide,['a','c'],big,{type:'cut',cut:{axis:'horizontal',start:0,end:.1}});
  expect(r.guide.steps[0].cuts).toEqual([{axis:'horizontal',start:0,end:.1}]);expect(r.guide.steps[2].cuts?.[0].end).toBeCloseTo(.2);
  expect(applyBatchEdit(guide,['c'],big,{type:'cut',cut:{axis:'horizontal',start:0,end:.9}}).skipped).toBe(1);
 });
});
