import {describe,expect,it} from 'vitest';
import {cleanMarkupDefaults,styleFor} from './markupDefaults';
import {newAnnotation} from './imageGeometry';

describe('markup defaults',()=>{
 it('drops values the host would reject and keeps valid ones',()=>{
  expect(cleanMarkupDefaults({arrow:{stroke:'#00FF00',strokeWidth:99,fontSize:12,shadow:'yes'},blur:{blurRadius:20.4},unknown:{stroke:'#000000'},text:{fill:'red'}}))
   .toEqual({arrow:{stroke:'#00FF00',fontSize:12},blur:{blurRadius:20}});
  expect(cleanMarkupDefaults(null)).toEqual({});
 });
 it('layers the account default over the built-in style per tool',()=>{
  const defaults={arrow:{strokeWidth:10}};
  expect(styleFor('arrow',defaults)).toMatchObject({stroke:'#e31837',strokeWidth:10});
  expect(styleFor('line',defaults).strokeWidth).toBe(3);
  expect(styleFor('redact',{}).fill).toBe('#202833');
 });
 it('uses a custom redaction colour but never a transparent redaction',()=>{
  const p={x:.1,y:.1},q={x:.2,y:.2};
  expect(newAnnotation('redact',p,q,{fill:'#000000'}).fill).toBe('#000000');
  expect(newAnnotation('redact',p,q,{fill:'transparent'}).fill).toBe('#202833');
 });
});
