//
//                                dbMango
//
// Copyright 2025 Deutsche Bank AG
// SPDX-License-Identifier: Apache-2.0
//
// Licensed under the Apache License, Version 2.0 (the "License");
//  you may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
// 
//      http://www.apache.org/licenses/LICENSE-2.0
// 
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//
grammar MongoAggregationForHumans;
import JsonGrammar;

file
    : 'FROM' source_def pipeline_def EOF
    ;

identifier
    : VARIABLE
    | 'LIMIT' | 'SKIP' | 'SAMPLE' | 'COUNT' | 'ROOT' | 'WITH' | 'REDACT' | 'USING'
    | 'UNSET' | 'SET' | 'SEARCH' | 'META' | 'VECTOR' | 'RANK' | 'FUSION' | 'SCORE'
    | 'CHANGE' | 'STREAM' | 'INSPECT' | 'COLLECTION' | 'INDEXES' | 'PLAN' | 'CACHE'
    | 'OPERATIONS' | 'SESSIONS' | 'LOCAL' | 'CLUSTER' | 'CATALOG' | 'SAMPLED'
    | 'QUERIES' | 'QUERY' | 'SETTINGS' | 'STATS' | 'SHARDED' | 'DISTRIBUTION'
    | 'SPLIT' | 'LARGE' | 'EVENTS' | 'UNION' | 'GRAPH' | 'START' | 'CONNECT' | 'TO'
    | 'MAX' | 'DEPTH' | 'RESTRICT' | 'GEO' | 'NEAR' | 'DISTANCE' | 'KEY' | 'MIN'
    | 'SPHERICAL' | 'DENSIFY' | 'PARTITION' | 'STEP' | 'UNIT' | 'BOUNDS' | 'FULL'
    | 'FILL' | 'FIELDS' | 'OUTPUT' | 'VALUE' | 'METHOD' | 'LINEAR' | 'LOCF'
    | 'WINDOW' | 'OVER' | 'DOCUMENTS' | 'RANGE' | 'CURRENT' | 'UNBOUNDED'
    | 'OUT' | 'DATABASE' | 'TIMESERIES' | 'MERGE' | 'INTO' | 'WHEN' | 'MATCHED'
    | 'INSERT' | 'DISCARD' | 'FAIL' | 'KEEP' | 'EXISTING' | 'JSON' | 'PRESERVE' | 'EMPTY'
    ;

object_name: identifier | STRING;

source_def: STRING | 'DATABASE' STRING | 'DOCUMENTS' (json | expression);

pipeline_def
    : 'PIPELINE' '{' stages_list? '}'
    ;

 stages_list
    : stage_def
    | stages_list stage_def
    ;

stage_def
    : match_def      ('OPTIONS' json)?
    | bucket_def     ('OPTIONS' json)?
    | facet_def      ('OPTIONS' json)?
    | addfields_def  ('OPTIONS' json)?
    | project_def    ('OPTIONS' json)?
    | group_by_def   ('OPTIONS' json)?
    | sort_def       ('OPTIONS' json)?
    | join_def       ('OPTIONS' json)?
    | unwind_def     ('OPTIONS' json)?
    | replace_def    ('OPTIONS' json)?
    | do_def         ('OPTIONS' json)?
    | scalar_stage_def ('OPTIONS' json)?
    | expression_stage_def ('OPTIONS' json)?
    | unset_def
    | raw_stage_def ('OPTIONS' json)?
    | union_def ('OPTIONS' json)?
    | graph_def ('OPTIONS' json)?
    | geo_def ('OPTIONS' json)?
    | densify_def ('OPTIONS' json)?
    | fill_def ('OPTIONS' json)?
    | window_def ('OPTIONS' json)?
    | documents_def
    | out_def ('OPTIONS' json)?
    | merge_def ('OPTIONS' json)?
    ;

scalar_stage_def
    : kind=('LIMIT' | 'SKIP' | 'SAMPLE') NUMBER
    | 'COUNT' 'AS' (identifier | STRING)
    ;

expression_stage_def
    : 'COUNT' 'BY' expression
    | 'REPLACE' 'ROOT' 'WITH' expression
    | 'REPLACE' 'WITH' expression
    | 'REDACT' 'USING' expression
    ;

unset_def
    : 'UNSET' (var_list | STRING)
    ;

raw_stage_def
    : raw_stage_keyword json
    | 'SPLIT' 'LARGE' 'EVENTS'
    ;

raw_stage_keyword
    : 'SEARCH' 'META'?
    | 'VECTOR' 'SEARCH'
    | 'RANK' 'FUSION'
    | 'SCORE' 'FUSION'?
    | 'CHANGE' 'STREAM'
    | 'INSPECT' ('COLLECTION' | 'INDEXES' | 'PLAN' 'CACHE' | 'OPERATIONS'
        | 'SESSIONS' | 'LOCAL' 'SESSIONS' | 'SEARCH' 'INDEXES' | 'CLUSTER' 'CATALOG'
        | 'SAMPLED' 'QUERIES' | 'QUERY' 'SETTINGS' | 'QUERY' 'STATS'
        | 'SHARDED' 'DISTRIBUTION')
    ;

union_def: 'UNION' 'WITH' STRING? pipeline_def?;
graph_def
    : 'GRAPH' 'JOIN' STRING 'AS' name=identifier
      'START' 'WITH' expression 'CONNECT' fromField=identifier 'TO' toField=identifier
      ('MAX' 'DEPTH' NUMBER)? ('DEPTH' 'AS' depthField=identifier)? ('RESTRICT' json)?
    ;
geo_def
    : 'GEO' 'NEAR' near=json ('DISTANCE' 'AS' distance=identifier)?
      ('KEY' key=identifier)? ('MIN' minimum=NUMBER)? ('MAX' maximum=NUMBER)?
      ('SPHERICAL' spherical=boolean_value)? ('QUERY' query=json)?
    ;
boolean_value: 'true' | 'false';
densify_def
    : 'DENSIFY' identifier ('PARTITION' 'BY' var_list)?
      'STEP' NUMBER ('UNIT' STRING)? 'BOUNDS' ('FULL' | 'PARTITION' | expression_array)
    ;
fill_def
    : 'FILL' ('PARTITION' ('BY' expression | 'FIELDS' var_list))?
      ('SORT' 'BY' sort_var_list)? 'OUTPUT' '{' fill_assignment (',' fill_assignment)* '}'
    ;
fill_assignment
    : 'VALUE' expression 'AS' identifier
    | 'METHOD' method=('LINEAR' | 'LOCF') 'AS' identifier
    ;
window_def
    : 'WINDOW' ('PARTITION' 'BY' expression)? ('SORT' 'BY' sort_var_list)?
      'OUTPUT' '{' window_assignment (',' window_assignment)* '}'
    ;
window_assignment: expression 'AS' identifier ('OVER' window_frame)?;
window_frame: frameKind=('DOCUMENTS' | 'RANGE') '[' window_bound ',' window_bound ']' ('UNIT' STRING)?;
window_bound: NUMBER | MINUS NUMBER | PLUS NUMBER | 'CURRENT' | 'UNBOUNDED';
documents_def: 'DOCUMENTS' (json | expression);
out_def: 'OUT' 'TO' target_def ('TIMESERIES' json)?;
target_def: STRING | 'DATABASE' database=STRING 'COLLECTION' collection=STRING;
merge_def
    : 'MERGE' 'INTO' target_def ('ON' (var_list | onName=STRING))? ('LET' let_list)?
      ('WHEN' 'MATCHED' matched_action)?
      ('WHEN' NOT 'MATCHED' notMatched=('INSERT' | 'DISCARD' | 'FAIL'))?
    ;
matched_action: 'REPLACE' | 'KEEP' 'EXISTING' | 'MERGE' | 'FAIL' | pipeline_def;

match_def: 'WHERE' (expression | object)
    ;

bucket_def
    : 'BUCKET' expression 'BOUNDARIES' NUMBER (',' NUMBER)* ('DEFAULT' defaultBucket=(NUMBER | STRING))? ('LET' let_list)? # BucketPlain
    | 'BUCKET' 'AUTO' expression 'BUCKETS' NUMBER ('GRANULARITY'  STRING)? ('LET' let_list)?                               # BucketAuto
    ;

facet_def
    : 'FACET' identifier pipeline_def (',' identifier pipeline_def)*
    ;

addfields_def
    : ('ADD' | 'SET') let_list
    ;

project_def
    : 'PROJECT' ('ID' '{' id_list=let_list '}')? data_list=let_list     # ProjectInclude
    | 'PROJECT' 'EXCLUDE' var_list                                      # ProjectExclude
    ;

replace_def
    : 'REPLACE' ('ID' '{' id_list=let_list '}')? data_list=let_list
    ;


group_by_def: 'GROUP' 'BY' id_list=let_list ('LET' data_list=let_list)?
    ;

sort_def: 'SORT' 'BY' sort_var_list
    ;

join_def: 'JOIN' collection=STRING? 'AS' alias_name ('ON' equivalence_list)? ('LET' let_list )? (pipeline_def)?
    ;

alias_name: identifier | STRING;

unwind_def: 'UNWIND' (STRING | identifier ('INDEX' identifier)? ('PRESERVE' 'EMPTY' boolean_value)?)
    ;

do_def: 'DO' json
    ;

equivalence_list
    : left=identifier '==' right=identifier       #VarEquivalence
    | equivalence_list ',' equivalence_list   #EquivalenceList
    ;

sort_var_list
    : identifier (ASC | DESC)?
    | sort_var_list ',' sort_var_list
    ;

var_list
    : identifier
    | var_list ',' var_list
    ;

let_list
    : let_list_item
    | let_list ',' let_list
    ;

let_list_item
    : 'JSON'? parameter                             # LetParameter
    | expression ('AS' (identifier | STRING))?        # LetExpressionAs
    | '[' let_list ']' ('AS' (identifier | STRING))?  # LetArray
    | '{' let_list '}' ('AS' (identifier | STRING))?  # LetObject
    ;

expression
    : comparizon_expression ( (AND | OR) comparizon_expression )*
    ;

comparizon_expression
    : additive_expression ( (EQ | NEQ | LT | LTE | GT | GTE) additive_expression )*
    ;

additive_expression
    : multiplicative_expression ( (PLUS | MINUS) multiplicative_expression )*
    ;

multiplicative_expression
    : unary_expression ( (MUL | DIV) unary_expression )*
    ;

unary_expression
    : (PLUS | MINUS | NOT) unary_expression                   # UnaryExpression
    | brackets_expression                                     # PrimaryExpression
    ;

brackets_expression
    : atom                                                    # AtomExpression
    | identifier NOT? 'IN' '(' expression (',' expression)* ')' # InExpression
    | identifier '(' (unnamed_args_list | named_args_list ) ')' # FuncExpression
    | identifier 'IS' json                                      # ProjectionExpression
    | identifier NOT? 'EXISTS'                                  # ExistsExpression
    | '(' expression ')'                                      # BracketsExpression
    ;

named_args_list
    : left=identifier ':' expression
    |  left=identifier ':' expression_array
    | named_args_list ',' named_args_list
    ;

unnamed_args_list
    : expression 
    | expression_array
    | unnamed_args_list ',' unnamed_args_list
    ;

expression_array
    : '[' expression_array_item (',' expression_array_item)* ']'
    | '[' ']'
    ;

expression_array_item
    : expression
    | expression_array
    ;


atom
    : parameter
    | 'JSON' parameter
    | STRING
    | NUMBER
    | 'true'
    | 'false'
    | 'null'
    | identifier
    | SYSTEM_VARIABLE
    | 'JSON' json
    ;

AND: 'AND' | '&&';
OR: 'OR' | '||';
NOT: 'NOT' | '!';
EQ: '==';
NEQ: '<>' | '!=';
GT: '>';
GTE: '>=';
LT: '<';
LTE: '<=';
ASC: 'ASC';
DESC: 'DESC';
MUL: '*';
DIV: '/';
PLUS: '+';
MINUS: '-';
