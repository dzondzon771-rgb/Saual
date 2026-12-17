'use strict';
{
    const editor=$('#editor'),questions=$('#questions');
    const all=()=>$$('.edit-question',questions);
    let changed=false;
    function mark(){changed=true;}
    function limits(q){
        const kind=+$('.kind',q).value;
        q.dataset.kind=kind;
        const opts=$$('.option',q);
        $('.options',q).hidden=kind>1;
        $('[data-option]',q).hidden=kind>1||opts.length>=20;
        $('.scale',q).hidden=kind!==2;
        $('.written',q).hidden=kind!==3;
        $('.yes-no',q).hidden=kind!==4;
        $('.short-text',q).hidden=kind!==5;
        const seen=new Set();
        opts.forEach((opt,i)=>{
            const field=$('input',opt);
            field.disabled=kind>1;field.placeholder=(i+1)+'-нұсқа';
            $('.remove',opt).disabled=opts.length<=2;
            validateText(field);
            const key=field.value.trim().toLocaleLowerCase('kk');
            if(key && seen.has(key))field.setCustomValidity('Нұсқалар қайталанбауы керек.');
            seen.add(key);
        });
        validateText($('.prompt',q));
    }
    function reindex(){
        const list=all();$('#questionCount').textContent=list.length;
        $('#addQuestion').disabled=list.length>=50;
        list.forEach((q,i)=>{
            $('.q-label',q).textContent=(i+1)+'-сұрақ';
            $('[data-move="-1"]',q).disabled=i===0;
            $('[data-move="1"]',q).disabled=i===list.length-1;
            $('[data-remove]',q).disabled=list.length===1;
            $('[data-clone]',q).disabled=list.length>=50;
            limits(q);
        });
    }
    function addOption(q,value=''){
        const opt=$('#option-template').content.firstElementChild.cloneNode(true);
        $('input',opt).value=value;
        $('button',opt).onclick=()=>{opt.remove();limits(q);mark();};
        $('.options',q).append(opt);
        return $('input',opt);
    }
    function read(q){
        const kind=+$('.kind',q).value;
        return {text:$('.prompt',q).value.trim(),kind,required:$('.required',q).checked,
            choices:kind>1?[]:$$('.option input',q).map(el=>el.value.trim())};
    }
    function write(d={text:'',kind:0,choices:[],required:true},after=null){
        if(all().length>=50)return;
        const q=$('#question-template').content.firstElementChild.cloneNode(true);
        $('.prompt',q).value=d.text;
        $('.kind',q).value=d.kind;
        $('.required',q).checked=d.required;
        (d.kind>1||d.choices.length<2?['','']:d.choices).forEach(v=>addOption(q,v));
        $('[data-option]',q).onclick=()=>{if($$('.option',q).length>=20)return;addOption(q).focus();limits(q);mark();};
        $('[data-clone]',q).onclick=()=>{write(read(q),q);reindex();mark();$('.prompt',q.nextElementSibling).focus();};
        $('[data-remove]',q).onclick=()=>{q.remove();reindex();mark();};
        $$('[data-move]',q).forEach(btn=>btn.onclick=()=>{
            if(+btn.dataset.move===1)q.nextElementSibling.after(q);
            else q.previousElementSibling.before(q);
            reindex();mark();q.scrollIntoView({block:'nearest'});
        });
        q.addEventListener('input',()=>limits(q));
        if(after)after.after(q);else questions.append(q);
        return q;
    }
    const title=$('#survey-title'),description=$('#description');
    const start=JSON.parse($('#payload').value);
    start.questions.forEach(d=>write(d));
    reindex();validateText(title);
    editor.addEventListener('input',()=>{mark();validateText(title);});
    $('#addQuestion').onclick=()=>{
        const q=write();reindex();mark();if(q)$('.prompt',q).focus();
    };
    const data=()=>({title:title.value.trim(),description:description.value.trim(),
        theme:$('input[name=theme]:checked').value,questions:all().map(read)});
    editor.addEventListener('submit',()=>{
        $('#payload').value=JSON.stringify(data());changed=false;
    });
    window.addEventListener('beforeunload',e=>{if(changed){e.preventDefault();e.returnValue=true;}});
    $('#preview').onclick=()=>{
        if(!editor.reportValidity())return;
        const input=data(), div=$('#previewContents');
        const make=(tag,text,cls='')=>{
            const el=document.createElement(tag);el.className=cls;el.textContent=text;return el;
        };
        div.replaceChildren(make('h2',input.title),make('p',input.description,'preserve'));
        input.questions.forEach((q,i)=>{
            const card=make('section','','preview-question');
            card.append(make('h3',(i+1)+'. '+q.text+(q.required?' *':'')));
            if(q.kind===3 || q.kind===5){
                const t=make(q.kind===3?'textarea':'input','');
                t.maxLength=q.kind===3?2000:200;
                t.placeholder=q.kind===3?'Жауабыңызды жазыңыз':'Қысқа жауап';
                card.append(t);
            }else{
                const list=make('div','',q.kind===2?'scale':'option-list');
                (q.kind===2?['1','2','3','4','5']:q.kind===4?['Иә','Жоқ']:q.choices).forEach(option=>{
                    const label=make('label','','pick'),control=document.createElement('input');
                    control.type=q.kind===1?'checkbox':'radio';control.name='preview-'+i;
                    label.append(control,make('span',option));list.append(label);
                });
                card.append(list);
            }
            div.append(card);
        });
        $('#previewDialog').showModal();
    };
}
